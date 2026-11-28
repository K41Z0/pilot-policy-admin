using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

public static partial class PolicyValidator
{
    /// <summary>
    /// The limits of the selected coverages: one of the limit sets the coverage offers, a positive amount
    /// where the amount is entered, the value of the object where the limit is its insured value, and the
    /// published percentage of the base coverage where the limit is derived.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckLimits(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        foreach (Coverage coverage in policy.ActiveCoverages)
        {
            CoverageDefinition? definition = line.FindCoverage(coverage.Code);
            if (definition is null || coverage.Limits.Count == 0)
            {
                continue;
            }

            if (!definition.LimitSets.Any(set => SameLimits(set.Limits, coverage.Limits)))
            {
                yield return Block(PolicyRuleCodes.CoverageLimitUnknown, coverage.Code, coverage.CoverageId);
            }

            foreach (Limit limit in coverage.Limits)
            {
                if (limit.DerivedFrom is { } derivation)
                {
                    foreach (PolicyIssue issue in CheckDerivedLimit(policy, coverage, limit, derivation))
                    {
                        yield return issue;
                    }

                    continue;
                }

                if (limit.Scope == LimitScope.SumInsured)
                {
                    foreach (PolicyIssue issue in CheckSumInsured(policy, coverage, limit))
                    {
                        yield return issue;
                    }

                    continue;
                }

                if (limit.Amount <= 0m)
                {
                    yield return Block(PolicyRuleCodes.LimitAmountInvalid, coverage.Code, coverage.CoverageId);
                }
            }
        }
    }

    /// <summary>
    /// The deductibles of the selected coverages: the type and the value agree, the option is one the
    /// coverage offers, the deductible is not above the limit it applies to, and a deductible of a group is
    /// chosen once for the policy — the homeowners base deductible of A is the one of B, C and D.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckDeductibles(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        Dictionary<string, List<Deductible>> chosenGroups = new(StringComparer.Ordinal);

        foreach (Coverage coverage in policy.ActiveCoverages)
        {
            CoverageDefinition? definition = line.FindCoverage(coverage.Code);
            if (definition is null)
            {
                continue;
            }

            foreach (Deductible deductible in coverage.Deductibles)
            {
                if (!IsUsable(deductible))
                {
                    yield return Block(PolicyRuleCodes.DeductibleInvalid, coverage.Code, coverage.CoverageId);
                }

                if (!IsOffered(deductible, definition))
                {
                    yield return Block(PolicyRuleCodes.DeductibleUnknown, coverage.Code, coverage.CoverageId);
                }

                if (deductible.Type == DeductibleType.Fixed
                    && coverage.Limits.Count > 0
                    && deductible.Amount > coverage.Limits.Min(limit => limit.Amount))
                {
                    yield return Block(PolicyRuleCodes.DeductibleAboveLimit, coverage.Code, coverage.CoverageId);
                }

                if (deductible.Group is { } group)
                {
                    if (!chosenGroups.TryGetValue(group, out List<Deductible>? choices))
                    {
                        choices = [];
                        chosenGroups[group] = choices;
                    }

                    choices.Add(deductible);
                }
            }
        }

        foreach ((string group, List<Deductible> choices) in chosenGroups)
        {
            foreach (Coverage coverage in policy.ActiveCoverages)
            {
                CoverageDefinition? definition = line.FindCoverage(coverage.Code);
                bool offersGroup = definition is not null
                    && definition.Deductibles.Any(option => string.Equals(option.Group, group, StringComparison.Ordinal));
                bool carriesGroup = coverage.Deductibles.Any(deductible => string.Equals(deductible.Group, group, StringComparison.Ordinal));

                if (offersGroup && !carriesGroup)
                {
                    yield return Block(PolicyRuleCodes.DeductibleGroupMissing, group, coverage.CoverageId);
                }
            }

            if (choices.Distinct().Count() > 1)
            {
                yield return Block(PolicyRuleCodes.DeductibleGroupConflict, group);
            }
        }
    }

    /// <summary>A limit of insured value carries the value of its object, never an entered amount.</summary>
    private static IEnumerable<PolicyIssue> CheckSumInsured(Policy policy, Coverage coverage, Limit limit)
    {
        InsuredObject? insuredObject = policy.FindObject(coverage.ObjectId);
        if (insuredObject?.SumInsured is not { } sumInsured)
        {
            yield return Block(PolicyRuleCodes.SumInsuredMissing, coverage.Code, coverage.ObjectId);
        }
        else if (limit.Amount != sumInsured)
        {
            yield return Block(PolicyRuleCodes.SumInsuredMismatch, coverage.Code, coverage.CoverageId);
        }
    }

    /// <summary>A derived limit carries the published percentage of the same limit of its base coverage.</summary>
    private static IEnumerable<PolicyIssue> CheckDerivedLimit(
        Policy policy,
        Coverage coverage,
        Limit limit,
        DerivedFrom derivation)
    {
        if (string.Equals(derivation.CoverageCode, coverage.Code, StringComparison.Ordinal))
        {
            yield return Block(PolicyRuleCodes.DerivedBaseMissing, coverage.Code, coverage.CoverageId);
            yield break;
        }

        Coverage? baseCoverage = policy.ActiveCoverages.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, derivation.CoverageCode, StringComparison.Ordinal));
        Limit? baseLimit = baseCoverage?.Limits.FirstOrDefault(candidate => candidate.Scope == limit.Scope);
        if (baseLimit is null)
        {
            yield return Block(PolicyRuleCodes.DerivedBaseMissing, derivation.CoverageCode, coverage.CoverageId);
            yield break;
        }

        decimal expected = Round(baseLimit.Amount * derivation.Percent / 100m);
        if (limit.Amount != expected)
        {
            yield return Block(PolicyRuleCodes.DerivedAmountMismatch, coverage.Code, coverage.CoverageId);
        }
    }

    private static bool SameLimits(IReadOnlyList<LimitEntry> entries, IReadOnlyList<Limit> limits)
    {
        if (entries.Count != limits.Count)
        {
            return false;
        }

        for (int index = 0; index < entries.Count; index++)
        {
            if (!SameLimit(entries[index], limits[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether the chosen limit is the catalog entry. A derived limit is compared by its derivation and not
    /// by its money, because the money follows from the base coverage; an insured value is compared by its
    /// scope, because the object supplies the money.
    /// </summary>
    private static bool SameLimit(LimitEntry entry, Limit limit)
    {
        if (entry.Scope != limit.Scope)
        {
            return false;
        }

        if (entry.DerivedFrom is { } entryDerived)
        {
            return limit.DerivedFrom is { } limitDerived
                && string.Equals(entryDerived.CoverageCode, limitDerived.CoverageCode, StringComparison.Ordinal)
                && entryDerived.Percent == limitDerived.Percent;
        }

        return entry.Scope == LimitScope.SumInsured || entry.Amount == limit.Amount;
    }

    /// <summary>Whether the type and the value of a deductible agree.</summary>
    private static bool IsUsable(Deductible deductible) => deductible.Type switch
    {
        DeductibleType.Fixed => deductible.Amount >= 0m,
        DeductibleType.Percent => deductible.Amount is >= 0m and <= 100m,
        DeductibleType.WaitingDays => deductible.Amount >= 0m && decimal.Truncate(deductible.Amount) == deductible.Amount,
        _ => false,
    };

    /// <summary>Whether the coverage offers the deductible the draft carries.</summary>
    private static bool IsOffered(Deductible deductible, CoverageDefinition definition) =>
        definition.Deductibles.Any(option =>
            option.Type == deductible.Type
            && option.Amount == deductible.Amount
            && option.Basis == deductible.Basis
            && string.Equals(option.Group, deductible.Group, StringComparison.Ordinal));

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
