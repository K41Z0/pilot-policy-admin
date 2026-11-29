using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// The content of a policy at one moment: the plan, the parties, the insured objects, the selected
/// coverages and the underwriting answers (docs/phase2-domain.md §6.2).
/// </summary>
/// <remarks>
/// <para>
/// A version holds the content as a full snapshot and never as a delta, so the same content type is
/// written by the first version, by an endorsement and by a document read back from storage. The ids
/// inside it are what makes a diff between two versions meaningful: the same id is the same thing, an
/// absent id was removed, an unknown id was added.
/// </para>
/// <para>
/// The content is the parts a policy insures, not the policy: identity, line, term, status and the
/// premium are the policy's and the version's. The coverages are the active ones — a coverage taken out
/// before the policy was bound is a fact of the draft, not a part of the contract, and the catalog
/// already knows the full offer.
/// </para>
/// </remarks>
public sealed record PolicyContent
{
    /// <summary>The plan of a line that sells plans, for example <c>STANDARD</c> for travel.</summary>
    public string? PlanCode { get; init; }

    /// <summary>The parties in the roles they hold.</summary>
    public required IReadOnlyList<Party> Parties { get; init; }

    /// <summary>The insured objects of the line.</summary>
    public required IReadOnlyList<InsuredObject> Objects { get; init; }

    /// <summary>The selected coverages with their limits and deductibles.</summary>
    public required IReadOnlyList<Coverage> Coverages { get; init; }

    /// <summary>The answers to the questions of the catalog version.</summary>
    public required IReadOnlyList<UnderwritingAnswer> Answers { get; init; }

    /// <summary>The content of a draft, as version 1 or an endorsement writes it.</summary>
    /// <param name="draft">The draft, at any status.</param>
    /// <returns>The active coverages of the draft with its parties, objects and answers.</returns>
    /// <exception cref="ArgumentNullException">The draft is null.</exception>
    public static PolicyContent FromDraft(Policy draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        return new PolicyContent
        {
            PlanCode = draft.PlanCode,
            Parties = draft.Parties,
            Objects = draft.Objects,
            Coverages = draft.ActiveCoverages,
            Answers = draft.Answers,
        };
    }

    /// <summary>
    /// Replays the content as the draft it describes, at the status the policy records.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the phase-1 aggregate rebuilt from a stored snapshot, and it is how the rules of the
    /// contract are applied to a version: the parts are set through the same operations a reader's edits
    /// use, the policy is bound against the catalog version it is pinned to, and it is then issued. A
    /// content that the rules of an issued policy refuse cannot be replayed, which is exactly the finding
    /// an endorsement returns.
    /// </para>
    /// <para>
    /// The moments are the policy's: the parts are set at the bind, the policy is bound and issued at the
    /// moments it records. Nothing is read from the clock — a replay of a stored policy produces the same
    /// draft on every machine and on every day.
    /// </para>
    /// </remarks>
    /// <param name="policy">The policy whose identity, term and moments the draft carries.</param>
    /// <param name="line">The catalog version the policy is pinned to.</param>
    /// <returns>The draft at the status the policy records, or the first reason it cannot be replayed.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public Result<Policy> ToDraft(IssuedPolicy policy, LineDefinition line)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(line);

        if (policy.PolicyNumber is not { } policyNumber)
        {
            return Result.Failure<Policy>(Error.Of(
                RegistryRuleCodes.VersionContentIncomplete,
                "A registry policy records its policy number; this one does not."));
        }

        Result<Policy> created = Policy.Create(
            policy.PolicyId,
            policy.LobCode,
            policy.CatalogVersion,
            policy.QuoteNumber,
            policy.QuoteDate,
            policy.Term.EffectiveDate,
            policy.Term.ExpirationDate,
            policy.JurisdictionCode,
            policy.CurrencyCode,
            policy.CreatedAt);
        if (created.IsFailure)
        {
            return created;
        }

        Policy draft = created.Value;
        DateTimeOffset at = policy.BoundAt;

        List<Func<Result>> steps = [];
        if (PlanCode is { } plan)
        {
            steps.Add(() => draft.SetPlan(plan, at));
        }

        if (policy.Form is { } form)
        {
            steps.Add(() => draft.SetForm(form, at));
        }

        steps.AddRange(Parties.Select(party => (Func<Result>)(() => draft.SetParty(party, at))));
        steps.AddRange(Objects.Select(insuredObject => (Func<Result>)(() => draft.SetObject(insuredObject, at))));
        steps.AddRange(Coverages.Select(coverage => (Func<Result>)(() => draft.SetCoverage(coverage, at))));
        steps.AddRange(Answers.Select(answer => (Func<Result>)(() => draft.SetAnswer(answer, at))));

        foreach (Func<Result> step in steps)
        {
            Result applied = step();
            if (applied.IsFailure)
            {
                return Result.Failure<Policy>(applied.Error!);
            }
        }

        Result bound = draft.Bind(line, policyNumber, policy.BoundAt);
        if (bound.IsFailure)
        {
            return Result.Failure<Policy>(bound.Error!);
        }

        Result issued = draft.Issue(policy.IssuedAt);
        return issued.IsFailure ? Result.Failure<Policy>(issued.Error!) : Result.Success(draft);
    }
}
