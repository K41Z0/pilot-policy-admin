using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// Prices an endorsement without writing it: the version it would produce, the day it would take effect and
/// the amount the policy would be charged (ARCHITECTURE.md §10.3).
/// </summary>
/// <remarks>
/// <para>
/// A wizard recalculates the premium while a reader edits a change, and the number it shows has to be the
/// number the policy is written with or the reader is promised one amount and charged another. The preview is
/// therefore not a second pricing path: it runs the evaluation of <see cref="ApplyEndorsement"/> and stops
/// before the store, so a change the apply would refuse is refused here with the same code.
/// </para>
/// <para>
/// The use case writes nothing — it reads the registry and prices in memory — so a reader may edit as often as
/// they like without a version being written by looking at one.
/// </para>
/// </remarks>
public sealed class PreviewEndorsement
{
    private readonly IPolicyRepository _repository;
    private readonly ILineCatalog _catalog;
    private readonly IRatingService _rating;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="repository">The registry the policy is read from.</param>
    /// <param name="catalog">The catalog the line of the policy is read from.</param>
    /// <param name="rating">The service that prices the resulting version.</param>
    /// <param name="clock">The clock the day of the change comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public PreviewEndorsement(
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

    /// <summary>Prices the change.</summary>
    /// <param name="policyId">The identity of the policy.</param>
    /// <param name="request">The changes and the content the policy is to have.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The version the change would write and the amount it would move, or the first reason it is refused.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    public async ValueTask<Result<EndorsementPreview>> ExecuteAsync(
        Guid policyId,
        EndorsementRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<EndorsementEvaluation> evaluation = await EndorsementEvaluator
            .EvaluateAsync(_repository, _catalog, _rating, policyId, request, _clock.Now, cancellationToken)
            .ConfigureAwait(false);

        return evaluation.IsFailure
            ? Result.Failure<EndorsementPreview>(evaluation.Error!)
            : Result.Success(EndorsementPreview.From(evaluation.Value));
    }
}
