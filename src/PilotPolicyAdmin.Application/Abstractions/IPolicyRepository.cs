using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Abstractions;

/// <summary>
/// The registry: the issued policies of the application, with their versions and their journal
/// (ARCHITECTURE.md §10, docs/phase2-domain.md §5, §12).
/// </summary>
/// <remarks>
/// <para>
/// One port for reading the registry and writing one policy at a time, because both sides answer the same
/// question — what is the state of this contract — and a second port that could write a version or a
/// transaction on its own would make it possible to store a version without its transaction. The unit of
/// consistency is the aggregate (docs/phase2-domain.md §3.6), so that is what the write side takes.
/// </para>
/// <para>
/// The members are asynchronous, unlike the draft store of phase 1. A port is the contract a real backend
/// implements, a browser cannot call a server in the same turn, and the user interface has to await
/// something either way — so awaiting is in the contract now and the mock answers a completed task. The
/// exception is deliberate: the draft store keeps documents in the browser's storage, which is the only
/// implementation it will ever have.
/// </para>
/// <para>
/// An implementation is an adapter (ARCHITECTURE.md §3.4): the mock keeps the policy files in
/// <c>localStorage</c>, a backend keeps them in a database, and neither adds a rule that the application
/// and the domain do not already hold.
/// </para>
/// </remarks>
public interface IPolicyRepository
{
    /// <summary>The rows of the registry that match a query, in the order the query asks for.</summary>
    /// <param name="query">The filter, the order and the page.</param>
    /// <param name="asOf">The day the readings of a row are taken on: in force, not yet effective, ended.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The page of rows, or the reason the registry could not be read.</returns>
    ValueTask<Result<PolicyRegistryPage>> ListAsync(
        PolicyRegistryQuery query,
        DateOnly asOf,
        CancellationToken cancellationToken = default);

    /// <summary>The aggregates the registry answers for a query: policies by status and the premium totals.</summary>
    /// <param name="query">The filter the rows are counted over, and the transaction range of the premium.</param>
    /// <param name="asOf">The day the readings of a row are taken on.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The summary, or the reason the registry could not be read.</returns>
    ValueTask<Result<PolicyRegistrySummary>> SummarizeAsync(
        PolicyRegistryQuery query,
        DateOnly asOf,
        CancellationToken cancellationToken = default);

    /// <summary>The aggregate of a policy: the record, its versions and its journal.</summary>
    /// <param name="policyId">The identity of the policy.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The aggregate, or <c>policy.not_found</c> when the registry does not hold it.</returns>
    ValueTask<Result<PolicyAggregate>> OpenAsync(Guid policyId, CancellationToken cancellationToken = default);

    /// <summary>Writes the aggregate of a policy the registry does not hold yet: issue, version 1 and new business.</summary>
    /// <param name="aggregate">The aggregate of a newly issued policy.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>Success, or the reason the policy was not written.</returns>
    /// <remarks>
    /// A number the registry already holds is refused with <c>policy.number_duplicate</c>: uniqueness is a
    /// fact of the registry and cannot be checked against a policy in isolation.
    /// </remarks>
    ValueTask<Result> AddAsync(PolicyAggregate aggregate, CancellationToken cancellationToken = default);

    /// <summary>Writes the next state of a policy the registry holds: a version with its transaction, or a cancellation.</summary>
    /// <param name="aggregate">The aggregate as the use case built it.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>Success, or the reason the state was not written.</returns>
    /// <remarks>
    /// The stored policy is replaced by the given one only where the given one extends it: a version or a
    /// transaction the store holds is never dropped, and no version, endorsement or transaction is deleted
    /// (<c>version.immutable</c>, <c>transaction.immutable</c>). An implementation must make the write
    /// atomic — a half-written endorsement is not a state this application has.
    /// </remarks>
    ValueTask<Result> SaveAsync(PolicyAggregate aggregate, CancellationToken cancellationToken = default);

    /// <summary>Whether the registry already holds a policy number.</summary>
    /// <param name="policyNumber">The number, for example <c>AUTO-2026-000417</c>.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The answer, or the reason the registry could not be read.</returns>
    ValueTask<Result<bool>> ContainsPolicyNumberAsync(string policyNumber, CancellationToken cancellationToken = default);
}
