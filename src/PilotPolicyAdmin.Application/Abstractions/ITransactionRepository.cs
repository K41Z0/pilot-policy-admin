using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Abstractions;

/// <summary>
/// The journal of the registry: the transactions of a policy, and the transactions of many policies in a
/// period (ARCHITECTURE.md §10, docs/phase2-domain.md §8).
/// </summary>
/// <remarks>
/// <para>
/// The port is read-only, and that is the design: a journal entry is written with the version it belongs to,
/// by the aggregate, through <see cref="IPolicyRepository.SaveAsync"/>. A second way in would be a second
/// way to break the rule that one endorsement writes one version and one transaction together.
/// </para>
/// <para>
/// The two reads answer two different questions. The journal of a policy is what the policy page shows; the
/// search is what a dashboard asks — the premium written over a period, the last transactions of the
/// registry — and it does not need the aggregates to answer.
/// </para>
/// </remarks>
public interface ITransactionRepository
{
    /// <summary>The journal of one policy, in processing order.</summary>
    /// <param name="policyId">The identity of the policy.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The entries, or <c>policy.not_found</c> when the registry does not hold the policy.</returns>
    ValueTask<Result<IReadOnlyList<PolicyTransaction>>> ReadJournalAsync(
        Guid policyId,
        CancellationToken cancellationToken = default);

    /// <summary>The entries of the registry that match a query, newest first.</summary>
    /// <param name="query">The policy, the type, the line, the transaction-date range and the count.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The entries, or the reason the journal could not be read.</returns>
    ValueTask<Result<IReadOnlyList<PolicyTransaction>>> SearchAsync(
        PolicyTransactionQuery query,
        CancellationToken cancellationToken = default);
}
