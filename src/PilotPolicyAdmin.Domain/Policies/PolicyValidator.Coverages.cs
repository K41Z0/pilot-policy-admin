using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

public static partial class PolicyValidator
{
    /// <summary>
    /// The selected coverages: at least one, each offered by the catalog version, attached to the object it
    /// insures, unique, with a limit, together satisfying the choices the line requires, and complete where
    /// the policy finances an object.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckCoverages(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        IReadOnlyList<Coverage> active = policy.ActiveCoverages;
        if (active.Count == 0)
        {
            yield return Block(PolicyRuleCodes.CoverageMissing);
            yield break;
        }

        Dictionary<string, Coverage> selected = new(StringComparer.Ordinal);
        HashSet<(Guid? ObjectId, string Code)> identities = [];

        foreach (Coverage coverage in active)
        {
            CoverageDefinition? definition = line.FindCoverage(coverage.Code);
            if (definition is null)
            {
                yield return Block(PolicyRuleCodes.CoverageUnknown, coverage.Code, coverage.CoverageId);
                continue;
            }

            selected[coverage.Code] = coverage;

            if (coverage.Category != definition.Category || coverage.Scope != definition.Scope)
            {
                yield return Block(PolicyRuleCodes.CoverageAttributeMismatch, coverage.Code, coverage.CoverageId);
            }

            if (!identities.Add((coverage.ObjectId, coverage.Code)))
            {
                yield return Block(PolicyRuleCodes.CoverageDuplicate, coverage.Code, coverage.CoverageId);
            }

            if (coverage.Scope == CoverageScope.PerObject)
            {
                if (coverage.ObjectId is null)
                {
                    yield return Block(PolicyRuleCodes.CoverageObjectRequired, coverage.Code, coverage.CoverageId);
                }
                else if (policy.FindObject(coverage.ObjectId) is null)
                {
                    yield return Block(PolicyRuleCodes.CoverageObjectUnknown, coverage.Code, coverage.CoverageId);
                }
            }
            else if (coverage.ObjectId is not null)
            {
                yield return Block(PolicyRuleCodes.CoverageObjectForbidden, coverage.Code, coverage.CoverageId);
            }

            if (coverage.Limits.Count == 0)
            {
                yield return Block(PolicyRuleCodes.CoverageLimitMissing, coverage.Code, coverage.CoverageId);
            }
        }

        foreach (CoverageDefinition definition in line.Coverages)
        {
            if (definition.Mandatory && !selected.ContainsKey(definition.Code))
            {
                yield return Block(PolicyRuleCodes.MandatoryCoverageMissing, definition.Code);
            }
        }

        foreach (CoverageRequirement requirement in line.Requirements)
        {
            int satisfied = requirement.Alternatives.Count(alternative => alternative.All(selected.ContainsKey));
            if (satisfied != 1)
            {
                yield return Block(PolicyRuleCodes.CoverageRequirementUnmet, requirement.Code);
            }
        }

        foreach (PolicyIssue issue in CheckFinancedVehicles(policy, line, active))
        {
            yield return issue;
        }
    }

    /// <summary>
    /// A vehicle that is leased or financed carries the coverages the line requires with it, and the policy
    /// names the mortgagee or loss payee that is paid first (docs/policy-document.md §4).
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckFinancedVehicles(
        Policy policy,
        LineDefinition line,
        IReadOnlyList<Coverage> active)
    {
        foreach (Vehicle vehicle in policy.Objects.OfType<Vehicle>().Where(vehicle => vehicle.IsLeasedOrFinanced))
        {
            foreach (string code in line.RequiredWhenFinanced)
            {
                bool covered = active.Any(coverage =>
                    string.Equals(coverage.Code, code, StringComparison.Ordinal) && coverage.ObjectId == vehicle.ObjectId);
                if (!covered)
                {
                    yield return Block(PolicyRuleCodes.FinancingCoverageMissing, code, vehicle.ObjectId);
                }
            }

            bool hasLossPayee = policy.Parties.Any(party => party.Roles.HasFlag(PartyRoles.MortgageeLossPayee));
            if (!hasLossPayee)
            {
                yield return Block(PolicyRuleCodes.LossPayeeMissing, nameof(PartyRoles.MortgageeLossPayee), vehicle.ObjectId);
            }
        }
    }
}
