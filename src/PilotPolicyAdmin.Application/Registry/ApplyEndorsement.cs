using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// Applies an endorsement: the resulting content is validated as an issued policy, priced for the whole
/// term, and written as the next version with its transaction (docs/phase2-domain.md §7).
/// </summary>
/// <remarks>
/// <para>
/// The whole resulting version is validated and re-rated, never the changed item: adding a young driver
/// changes factors of coverages nobody touched, so a delta price could not reproduce the engine's number for
/// the policy that results. A finding refuses the endorsement and nothing is stored — there is no draft
/// endorsement to come back to.
/// </para>
/// <para>
/// The rules the resulting version must satisfy are the phase-1 rules at the issued status, with the codes
/// they already have in phase 1, plus the two phase-2 floors of the aggregate: an auto policy keeps at least
/// one driver, and every policy keeps at least one insured object.
/// </para>
/// </remarks>
public sealed class ApplyEndorsement
{
    private readonly IPolicyRepository _repository;
    private readonly ILineCatalog _catalog;
    private readonly IRatingService _rating;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="repository">The registry the policy is read from and written to.</param>
    /// <param name="catalog">The catalog the line of the policy is read from.</param>
    /// <param name="rating">The service that prices the resulting version.</param>
    /// <param name="clock">The clock the day of the change comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public ApplyEndorsement(
        IPolicyRepository repository,
        ILineCatalog catalog,
        IRatingService rating,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rating);
        ArgumentNullException.ThrowIfNull(clock);

        _repository = repository;
        _catalog = catalog;
        _rating = rating;
        _clock = clock;
    }

    /// <summary>Applies the endorsement.</summary>
    /// <param name="policyId">The identity of the policy.</param>
    /// <param name="request">The changes, the reason and the content the policy is to have.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The policy as of today, or the first reason the change is refused.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    public async ValueTask<Result<OpenedPolicy>> ExecuteAsync(
        Guid policyId,
        EndorsementRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // The change is evaluated here and written after: the same evaluation a preview reads, so an amount a
        // reader was shown before confirming is the amount the journal records (ARCHITECTURE.md §10.3).
        Result<EndorsementEvaluation> evaluation = await EndorsementEvaluator
            .EvaluateAsync(_repository, _catalog, _rating, policyId, request, _clock.Now, cancellationToken)
            .ConfigureAwait(false);
        if (evaluation.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(evaluation.Error!);
        }

        PolicyAggregate endorsed = evaluation.Value.After;
        Result written = await _repository.SaveAsync(endorsed, cancellationToken).ConfigureAwait(false);
        return written.IsFailure
            ? Result.Failure<OpenedPolicy>(written.Error!)
            : Result.Success(OpenedPolicy.From(endorsed, _clock.Today));
    }
}
