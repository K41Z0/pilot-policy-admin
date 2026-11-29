using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// An amendment a reader asks for: the changes, the reason and the resulting content of the policy
/// (docs/phase2-domain.md §7).
/// </summary>
/// <remarks>
/// <para>
/// The request carries the content the policy is to have after the change, not a sequence of edits: the
/// wizard edits a copy of the current content, the item list says what it changed, and the domain checks
/// that the two agree — an added coverage is present, a removed one is absent, a changed one is present in
/// both. That is what makes a batch atomic: the content is one state, not a series of half-applied steps.
/// </para>
/// <para>
/// The premium is not part of the request. The use case prices the content against the catalog version the
/// policy is pinned to and takes the resulting snapshot, so an amount cannot be entered, guessed or carried
/// from a stale screen.
/// </para>
/// </remarks>
public sealed record EndorsementRequest
{
    /// <summary>The changes of the batch, at least one.</summary>
    public required IReadOnlyList<EndorsementItem> Items { get; init; }

    /// <summary>The content the policy is to have after the change.</summary>
    public required PolicyContent Content { get; init; }

    /// <summary>Why the policy is amended, where the reason was recorded.</summary>
    public PolicyChangeReason? Reason { get; init; }

    /// <summary>The text of the reason; required for <see cref="PolicyChangeReason.Other"/>.</summary>
    public string? ReasonText { get; init; }

    /// <summary>The sentence the journal shows for the change.</summary>
    public required string Description { get; init; }

    /// <summary>Who applied the change.</summary>
    public required string CreatedBy { get; init; }
}
