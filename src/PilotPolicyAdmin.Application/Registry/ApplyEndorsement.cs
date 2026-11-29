using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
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

        Result<PolicyAggregate> opened = await _repository.OpenAsync(policyId, cancellationToken);
        if (opened.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(opened.Error!);
        }

        PolicyAggregate aggregate = opened.Value;
        if (aggregate.Policy.Status != PolicyStatus.Issued)
        {
            return Result.Failure<OpenedPolicy>(Error.Of(
                RegistryRuleCodes.NotIssued,
                $"The policy {aggregate.Policy.PolicyNumber} is {aggregate.Policy.Status}; it cannot be endorsed."));
        }

        LineDefinition? line = _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, aggregate.Policy.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == aggregate.Policy.CatalogVersion);
        if (line is null)
        {
            return Result.Failure<OpenedPolicy>(Error.Of(
                RegistryRuleCodes.CatalogUnknown,
                $"No catalog version {aggregate.Policy.CatalogVersion} of {aggregate.Policy.LobCode} is registered."));
        }

        // The resulting content is replayed as the issued policy it describes: the phase-1 rules apply to a
        // version exactly as they apply to a draft, and a content that cannot be replayed is refused with the
        // code of the rule it breaks (docs/phase2-domain.md §7.4).
        Result<Policy> replayed = request.Content.ToDraft(aggregate.Policy, line);
        if (replayed.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(replayed.Error!);
        }

        PolicyValidationReport report = PolicyValidator.Validate(replayed.Value, line, PolicyStatus.Issued);
        if (!report.IsValid)
        {
            return Result.Failure<OpenedPolicy>(
                RegisterIssuedPolicy.FirstStop(report, RegistryRuleCodes.EndorsementVersionInvalid));
        }

        Result<RatingRequest> ratingRequest = DraftRatingRequest.Create(replayed.Value, line);
        if (ratingRequest.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(ratingRequest.Error!);
        }

        Result<PremiumSnapshot> snapshot = _rating.Rate(line, ratingRequest.Value);
        if (snapshot.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(snapshot.Error!);
        }

        Result<PolicyAggregate> endorsed = aggregate.Endorse(
            request.Items,
            request.Reason,
            request.ReasonText,
            request.Description,
            request.Content,
            snapshot.Value,
            request.CreatedBy,
            _clock.Now);
        if (endorsed.IsFailure)
        {
            return Result.Failure<OpenedPolicy>(endorsed.Error!);
        }

        Result written = await _repository.SaveAsync(endorsed.Value, cancellationToken);
        return written.IsFailure
            ? Result.Failure<OpenedPolicy>(written.Error!)
            : Result.Success(OpenedPolicy.From(endorsed.Value, _clock.Today));
    }
}
