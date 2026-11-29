using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// The evaluation an endorsement shares with its preview: the policy is opened, the resulting content is
/// validated and priced, and the aggregate writes the next version and its transaction — in memory, without
/// the store (ARCHITECTURE.md §10.3).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ApplyEndorsement"/> saves what this returns and <see cref="PreviewEndorsement"/> reads it, so the
/// amount a wizard shows before the reader confirms is the amount the journal records after: one evaluation,
/// two endings. A preview cannot price a change the apply would refuse, and a refusal of either is the same
/// finding of the same rule.
/// </para>
/// <para>
/// The result carries both states — the policy as it was and the policy as it would be — because the change a
/// reader is shown is the difference between them: the version that is replaced and the version that replaces
/// it. Neither state is written here.
/// </para>
/// </remarks>
internal static class EndorsementEvaluator
{
    /// <summary>Evaluates a change against the policy it amends, without writing it.</summary>
    /// <param name="repository">The registry the policy is read from.</param>
    /// <param name="catalog">The catalog the line of the policy is read from.</param>
    /// <param name="rating">The service that prices the resulting version.</param>
    /// <param name="policyId">The identity of the policy.</param>
    /// <param name="request">The changes, the reason and the content the policy is to have.</param>
    /// <param name="at">The moment the change is applied; its day is the effective date.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The policy before and after the change, or the first reason it is refused.</returns>
    internal static async ValueTask<Result<EndorsementEvaluation>> EvaluateAsync(
        IPolicyRepository repository,
        ILineCatalog catalog,
        IRatingService rating,
        Guid policyId,
        EndorsementRequest request,
        DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rating);
        ArgumentNullException.ThrowIfNull(request);

        Result<PolicyAggregate> opened = await repository.OpenAsync(policyId, cancellationToken).ConfigureAwait(false);
        if (opened.IsFailure)
        {
            return Result.Failure<EndorsementEvaluation>(opened.Error!);
        }

        PolicyAggregate aggregate = opened.Value;
        if (aggregate.Policy.Status != PolicyStatus.Issued)
        {
            return Result.Failure<EndorsementEvaluation>(Error.Of(
                RegistryRuleCodes.NotIssued,
                $"The policy {aggregate.Policy.PolicyNumber} is {aggregate.Policy.Status}; it cannot be endorsed."));
        }

        LineDefinition? line = catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, aggregate.Policy.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == aggregate.Policy.CatalogVersion);
        if (line is null)
        {
            return Result.Failure<EndorsementEvaluation>(Error.Of(
                RegistryRuleCodes.CatalogUnknown,
                $"No catalog version {aggregate.Policy.CatalogVersion} of {aggregate.Policy.LobCode} is registered."));
        }

        // The resulting content is replayed as the issued policy it describes: the phase-1 rules apply to a
        // version exactly as they apply to a draft, and a content that cannot be replayed is refused with the
        // code of the rule it breaks (docs/phase2-domain.md §7.4).
        Result<Policy> replayed = request.Content.ToDraft(aggregate.Policy, line);
        if (replayed.IsFailure)
        {
            return Result.Failure<EndorsementEvaluation>(replayed.Error!);
        }

        PolicyValidationReport report = PolicyValidator.Validate(replayed.Value, line, PolicyStatus.Issued);
        if (!report.IsValid)
        {
            return Result.Failure<EndorsementEvaluation>(
                RegisterIssuedPolicy.FirstStop(report, RegistryRuleCodes.EndorsementVersionInvalid));
        }

        Result<RatingRequest> ratingRequest = DraftRatingRequest.Create(replayed.Value, line);
        if (ratingRequest.IsFailure)
        {
            return Result.Failure<EndorsementEvaluation>(ratingRequest.Error!);
        }

        Result<PremiumSnapshot> snapshot = rating.Rate(line, ratingRequest.Value);
        if (snapshot.IsFailure)
        {
            return Result.Failure<EndorsementEvaluation>(snapshot.Error!);
        }

        Result<PolicyAggregate> endorsed = aggregate.Endorse(
            request.Items,
            request.Reason,
            request.ReasonText,
            request.Description,
            request.Content,
            snapshot.Value,
            request.CreatedBy,
            at);
        if (endorsed.IsFailure)
        {
            return Result.Failure<EndorsementEvaluation>(endorsed.Error!);
        }

        return Result.Success(new EndorsementEvaluation
        {
            Before = aggregate,
            After = endorsed.Value,
        });
    }
}
