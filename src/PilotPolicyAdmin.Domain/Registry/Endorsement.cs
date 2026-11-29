using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>What an endorsement item changes (docs/phase2-domain.md §7.1).</summary>
public enum EndorsementChangeType
{
    /// <summary>A coverage is added to the policy or taken out of it.</summary>
    Coverage = 0,

    /// <summary>A limit of a coverage is added, raised, lowered or dropped.</summary>
    Limit = 1,

    /// <summary>A deductible of a coverage is added, changed or dropped.</summary>
    Deductible = 2,

    /// <summary>A party in the driver role is added or removed, alone or as a batch.</summary>
    Driver = 3,

    /// <summary>An insured object is added, removed or changed.</summary>
    InsuredObject = 4,
}

/// <summary>What an endorsement item does to its target (docs/phase2-domain.md §7.1).</summary>
public enum EndorsementAction
{
    /// <summary>The target is new in the resulting version.</summary>
    Add = 0,

    /// <summary>The target of the previous version is absent from the resulting one.</summary>
    Remove = 1,

    /// <summary>The target exists in both versions and its content changed.</summary>
    Modify = 2,
}

/// <summary>
/// One change of an endorsement: what kind of thing, what happened to it, which id, and a sentence a
/// person reads (docs/phase2-domain.md §7.1).
/// </summary>
/// <remarks>
/// The item declares the change; the resulting version carries the state. The before-state is the previous
/// version and is not copied here, and the after-state is not copied either — a second copy of the content
/// in the change set would let the two disagree, and a diff between versions would then have two truths.
/// </remarks>
public sealed record EndorsementItem
{
    /// <summary>The kind of thing the item changes.</summary>
    public required EndorsementChangeType ChangeType { get; init; }

    /// <summary>
    /// What happened to it. A coverage and a driver are added or removed; a limit, a deductible and an
    /// insured object can also be modified (docs/phase2-domain.md §7.1).
    /// </summary>
    public required EndorsementAction Action { get; init; }

    /// <summary>The identity of the coverage, limit, party or object the item names.</summary>
    /// <remarks>
    /// A limit and a deductible have no identity of their own, so a <see cref="EndorsementChangeType.Limit"/>
    /// or <see cref="EndorsementChangeType.Deductible"/> item names the coverage it belongs to; several such
    /// items may name the same coverage in one batch, and the resulting version is validated against the
    /// catalog that publishes the limits and deductibles anyway.
    /// </remarks>
    public required Guid TargetId { get; init; }

    /// <summary>The sentence the journal and the version history show for this change.</summary>
    public required string Description { get; init; }
}

/// <summary>
/// An applied amendment of a policy: the change set, its reason and the version it produced
/// (docs/phase2-domain.md §3.3, §7).
/// </summary>
/// <remarks>
/// <para>
/// An endorsement is the typed detail of an <c>ENDORSEMENT</c> transaction, and it is immutable from the
/// moment it is applied. A batch is one endorsement with several items — adding two drivers is one
/// endorsement, one version, one rating run and one transaction, never two of each: all items apply or
/// none does.
/// </para>
/// <para>
/// The endorsement cannot change the identity of the contract: the policy number, the line, the currency,
/// the jurisdiction, the form, the original term and the named insured are fixed at issue
/// (docs/phase2-domain.md §7.3). The keys of an item are therefore a coverage, a limit, a deductible, a
/// driver or an object — and a target that would name anything else is refused by the aggregate.
/// </para>
/// </remarks>
public sealed record Endorsement
{
    /// <summary>The identity of the endorsement.</summary>
    public required Guid EndorsementId { get; init; }

    /// <summary>The policy the endorsement amends.</summary>
    public required Guid PolicyId { get; init; }

    /// <summary>The journal entry that carries it.</summary>
    public required Guid TransactionId { get; init; }

    /// <summary>The day the change takes effect; the day it is applied, in this phase.</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>Why the policy was amended, where the reason was recorded.</summary>
    public PolicyChangeReason? Reason { get; init; }

    /// <summary>The text of the reason; required for <see cref="PolicyChangeReason.Other"/>.</summary>
    public string? ReasonText { get; init; }

    /// <summary>The changes of the batch, at least one.</summary>
    public required IReadOnlyList<EndorsementItem> Items { get; init; }

    /// <summary>The moment the endorsement was applied.</summary>
    public required DateTimeOffset AppliedAt { get; init; }

    /// <summary>Creates the change set, or names the reason it is not one.</summary>
    /// <param name="endorsementId">The identity of the endorsement.</param>
    /// <param name="policyId">The policy the endorsement amends.</param>
    /// <param name="transactionId">The journal entry that carries it.</param>
    /// <param name="effectiveDate">The day the change takes effect.</param>
    /// <param name="reason">Why the policy was amended, where the reason was recorded.</param>
    /// <param name="reasonText">The text of the reason, where the reason requires one.</param>
    /// <param name="items">The changes of the batch.</param>
    /// <param name="appliedAt">The moment the endorsement was applied.</param>
    /// <returns>The change set, or the first reason it is not usable.</returns>
    /// <exception cref="ArgumentNullException">The items are null.</exception>
    public static Result<Endorsement> Create(
        Guid endorsementId,
        Guid policyId,
        Guid transactionId,
        DateOnly effectiveDate,
        PolicyChangeReason? reason,
        string? reasonText,
        IReadOnlyList<EndorsementItem> items,
        DateTimeOffset appliedAt)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0)
        {
            return Result.Failure<Endorsement>(Error.Of(
                RegistryRuleCodes.EndorsementEmpty,
                "An endorsement changes at least one thing."));
        }

        if (reason == PolicyChangeReason.Other && string.IsNullOrWhiteSpace(reasonText))
        {
            return Result.Failure<Endorsement>(Error.Of(
                RegistryRuleCodes.EndorsementReasonInvalid,
                "An endorsement for another reason carries the text that explains it."));
        }

        foreach (EndorsementItem item in items)
        {
            if (!Enum.IsDefined(item.ChangeType)
                || !Enum.IsDefined(item.Action)
                || !IsAllowed(item.ChangeType, item.Action))
            {
                return Result.Failure<Endorsement>(Error.Of(
                    RegistryRuleCodes.EndorsementItemInvalid,
                    "An endorsement item names a change the document does not allow for what it changes."));
            }

            if (item.TargetId == Guid.Empty || string.IsNullOrWhiteSpace(item.Description))
            {
                return Result.Failure<Endorsement>(Error.Of(
                    RegistryRuleCodes.EndorsementItemInvalid,
                    "An endorsement item names what it changes and describes the change."));
            }
        }

        Guid[] targets = [.. items
            .Where(item => item.ChangeType != EndorsementChangeType.Limit && item.ChangeType != EndorsementChangeType.Deductible)
            .Select(item => item.TargetId)];
        if (targets.Distinct().Count() != targets.Length)
        {
            return Result.Failure<Endorsement>(Error.Of(
                RegistryRuleCodes.EndorsementDuplicateTarget,
                "One endorsement names the same coverage, party or object twice."));
        }

        return Result.Success(new Endorsement
        {
            EndorsementId = endorsementId,
            PolicyId = policyId,
            TransactionId = transactionId,
            EffectiveDate = effectiveDate,
            Reason = reason,
            ReasonText = reasonText,
            Items = items,
            AppliedAt = appliedAt,
        });
    }

    /// <summary>Whether the document allows the action for the kind of thing the item changes.</summary>
    private static bool IsAllowed(EndorsementChangeType changeType, EndorsementAction action) => changeType switch
    {
        EndorsementChangeType.Coverage or EndorsementChangeType.Driver =>
            action is EndorsementAction.Add or EndorsementAction.Remove,
        _ => action is EndorsementAction.Add or EndorsementAction.Remove or EndorsementAction.Modify,
    };
}
