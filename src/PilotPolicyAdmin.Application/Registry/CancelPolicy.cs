using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// Cancels a policy: the cover ends, the record stays, and the journal gains one entry
/// (docs/phase2-domain.md §8.2, §10.5).
/// </summary>
/// <remarks>
/// <para>
/// Nothing is deleted. A cancelled policy keeps its term, its versions and its journal in the registry, and
/// it reads as cancelled from the day the cancellation is processed — the effective date says when cover
/// ends, not when the record changed.
/// </para>
/// <para>
/// The refund is computed from the current version, never entered: it is the unearned premium at the day
/// cover ends, which is the whole premium of version 1 for a cancellation processed before the term starts.
/// </para>
/// </remarks>
public sealed class CancelPolicy
{
    private readonly IPolicyRepository _repository;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="repository">The registry the policy is read from and written to.</param>
    /// <param name="clock">The clock the day of the cancellation comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public CancelPolicy(IPolicyRepository repository, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);

        _repository = repository;
        _clock = clock;
    }

    /// <summary>Cancels the policy.</summary>
    /// <param name="policyId">The identity of the policy.</param>
    /// <param name="reason">Why the policy is cancelled.</param>
    /// <param name="reasonText">The text of the reason, where the reason requires one.</param>
    /// <param name="description">The sentence the journal shows for the cancellation.</param>
    /// <param name="createdBy">Who cancelled the policy.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The policy as of today, or the first reason the cancellation is refused.</returns>
    /// <exception cref="ArgumentException">The description or the author is blank.</exception>
    public async ValueTask<Result<OpenedPolicy>> ExecuteAsync(
        Guid policyId,
        PolicyChangeReason reason,
        string? reasonText,
        string description,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentException.ThrowIfNullOrWhiteSpace(createdBy);

        Result<PolicyAggregate> opened = await _repository.OpenAsync(policyId, cancellationToken);
        if (opened.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(opened.Error!);
        }

        Result<PolicyAggregate> cancelled = opened.Value.Cancel(reason, reasonText, description, createdBy, _clock.Now);
        if (cancelled.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(cancelled.Error!);
        }

        Result written = await _repository.SaveAsync(cancelled.Value, cancellationToken);
        return written.IsFailure
            ? Result.Failure<OpenedPolicy>(written.Error!)
            : Result.Success(OpenedPolicy.From(cancelled.Value, _clock.Today));
    }
}
