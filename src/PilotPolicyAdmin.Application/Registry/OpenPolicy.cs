using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// Opens a policy of the registry: the aggregate with the readings of the day
/// (docs/phase2-domain.md §5, §12).
/// </summary>
/// <remarks>
/// The registry row lists a policy; opening it reads the contract. The use case returns the aggregate
/// itself, because the versions and the journal are the page: a summary of them would be a second model to
/// keep in step with the first.
/// </remarks>
public sealed class OpenPolicy
{
    private readonly IPolicyRepository _repository;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="repository">The registry the policy is read from.</param>
    /// <param name="clock">The clock the day of the readings comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public OpenPolicy(IPolicyRepository repository, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);

        _repository = repository;
        _clock = clock;
    }

    /// <summary>Opens the policy.</summary>
    /// <param name="policyId">The identity of the policy.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The policy as of today, or <c>policy.not_found</c> when the registry does not hold it.</returns>
    public async ValueTask<Result<OpenedPolicy>> ExecuteAsync(
        Guid policyId,
        CancellationToken cancellationToken = default)
    {
        if (policyId == Guid.Empty)
        {
            return Result.Failure<OpenedPolicy>(Error.Of(
                PolicyRuleCodes.IdentityInvalid,
                "A policy is opened by its identity, and the identity is empty."));
        }

        Result<PolicyAggregate> aggregate = await _repository.OpenAsync(policyId, cancellationToken);
        return aggregate.IsFailure
            ? Result.Failure<OpenedPolicy>(aggregate.Error!)
            : Result.Success(OpenedPolicy.From(aggregate.Value, _clock.Today));
    }
}
