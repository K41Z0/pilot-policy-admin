using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// Why a policy was amended or cancelled (docs/phase2-domain.md §3.3, §3.4).
/// </summary>
/// <remarks>
/// One vocabulary for both, because a reason answers one question — why did the contract change — and a
/// second list would only make the user interface translate the same sentence twice. <see cref="Other"/>
/// requires a text: a reason nobody can read later is not a reason.
/// </remarks>
public enum PolicyChangeReason
{
    /// <summary>The insured asked for the change.</summary>
    InsuredRequest = 0,

    /// <summary>The policy records something the insured did not ask for and that is being corrected.</summary>
    DataCorrection = 1,

    /// <summary>An underwriter required or allowed the change.</summary>
    Underwriter = 2,

    /// <summary>Another reason, with the text that explains it.</summary>
    Other = 3,
}

/// <summary>
/// The block a cancelled policy records: when it was cancelled, when cover ends, and why
/// (docs/phase2-domain.md §3.1, §10.5).
/// </summary>
/// <remarks>
/// The cancellation is not an edit of anything: it is the record that the contract ended before its
/// expiration date, and it stays readable with the versions and the journal the policy had. The effective
/// date says when cover ends, not when the record changed — a cancellation processed before the term
/// starts takes effect at inception and refunds the whole premium.
/// </remarks>
public sealed record PolicyCancellation
{
    /// <summary>The moment the cancellation was processed.</summary>
    public required DateTimeOffset CancelledAt { get; init; }

    /// <summary>The day cover ends: never before the term starts.</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>Why the policy was cancelled.</summary>
    public required PolicyChangeReason Reason { get; init; }

    /// <summary>The text of the reason; required for <see cref="PolicyChangeReason.Other"/>.</summary>
    public string? ReasonText { get; init; }

    /// <summary>Creates the block, or names the reason it cannot describe the cancellation.</summary>
    /// <param name="cancelledAt">The moment the cancellation was processed.</param>
    /// <param name="effectiveDate">The day cover ends.</param>
    /// <param name="reason">Why the policy was cancelled.</param>
    /// <param name="reasonText">The text of the reason, where the reason requires one.</param>
    /// <returns>The block, or the first reason it is not usable.</returns>
    public static Result<PolicyCancellation> Create(
        DateTimeOffset cancelledAt,
        DateOnly effectiveDate,
        PolicyChangeReason reason,
        string? reasonText)
    {
        if (cancelledAt == default)
        {
            return Result.Failure<PolicyCancellation>(Error.Of(
                RegistryRuleCodes.CancellationReasonInvalid,
                "A cancellation records the moment it was processed."));
        }

        if (reason == PolicyChangeReason.Other && string.IsNullOrWhiteSpace(reasonText))
        {
            return Result.Failure<PolicyCancellation>(Error.Of(
                RegistryRuleCodes.CancellationReasonInvalid,
                "A cancellation for another reason carries the text that explains it."));
        }

        return Result.Success(new PolicyCancellation
        {
            CancelledAt = cancelledAt,
            EffectiveDate = effectiveDate,
            Reason = reason,
            ReasonText = reasonText,
        });
    }
}
