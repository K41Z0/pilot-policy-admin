using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// Registers an issued policy: version 1 and the new-business transaction, written together
/// (docs/phase2-domain.md §4.1, §6.1, §8.1).
/// </summary>
/// <remarks>
/// <para>
/// This is the bridge between the two phases, and the only way a policy enters the registry. The draft is
/// already issued by <see cref="IssuePolicy"/>; this use case prices its content one last time, so the
/// premium the registry stores is the engine's output of the moment and not a number carried from a screen.
/// </para>
/// <para>
/// The policy number is checked against the registry, because uniqueness is a fact of the registry and not
/// of one policy: two drafts can legitimately be created from the same generator in two browser tabs.
/// </para>
/// </remarks>
public sealed class RegisterIssuedPolicy
{
    private readonly IPolicyRepository _repository;
    private readonly ILineCatalog _catalog;
    private readonly IRatingService _rating;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="repository">The registry the policy is written to.</param>
    /// <param name="catalog">The catalog the line of the policy is read from.</param>
    /// <param name="rating">The service that prices the content.</param>
    /// <param name="clock">The clock the moment of the registration comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public RegisterIssuedPolicy(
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

    /// <summary>Registers the policy.</summary>
    /// <param name="draft">The issued draft.</param>
    /// <param name="description">The sentence the journal shows for the new business.</param>
    /// <param name="createdBy">Who registered the policy.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The registry record, or the first reason the policy cannot enter the registry.</returns>
    /// <exception cref="ArgumentNullException">The draft is null.</exception>
    /// <exception cref="ArgumentException">The description or the author is blank.</exception>
    public async ValueTask<Result<IssuedPolicy>> ExecuteAsync(
        Policy draft,
        string description,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentException.ThrowIfNullOrWhiteSpace(createdBy);

        if (draft.Status != PolicyStatus.Issued)
        {
            return Result.Failure<IssuedPolicy>(Error.Of(
                RegistryRuleCodes.NotIssued,
                $"The policy {draft.QuoteNumber} is {draft.Status}; only an issued policy enters the registry."));
        }

        LineDefinition? line = _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, draft.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == draft.CatalogVersion);
        if (line is null)
        {
            return Result.Failure<IssuedPolicy>(Error.Of(
                RegistryRuleCodes.CatalogUnknown,
                $"No catalog version {draft.CatalogVersion} of {draft.LobCode} is registered."));
        }

        PolicyValidationReport report = PolicyValidator.Validate(draft, line, PolicyStatus.Issued);
        if (!report.IsValid)
        {
            return Result.Failure<IssuedPolicy>(FirstStop(report, RegistryRuleCodes.VersionContentIncomplete));
        }

        if (draft.PolicyNumber is not { } policyNumber)
        {
            return Result.Failure<IssuedPolicy>(Error.Of(
                RegistryRuleCodes.VersionContentIncomplete,
                "An issued policy records its policy number."));
        }

        Result<bool> known = await _repository.ContainsPolicyNumberAsync(policyNumber, cancellationToken);
        if (known.IsFailure)
        {
            return Result.Failure<IssuedPolicy>(known.Error!);
        }

        if (known.Value)
        {
            return Result.Failure<IssuedPolicy>(Error.Of(
                RegistryRuleCodes.NumberDuplicate,
                $"The registry already holds the policy number {policyNumber}."));
        }

        Result<RatingRequest> request = DraftRatingRequest.Create(draft, line);
        if (request.IsFailure)
        {
            return Result.Failure<IssuedPolicy>(request.Error!);
        }

        Result<PremiumSnapshot> snapshot = _rating.Rate(line, request.Value);
        if (snapshot.IsFailure)
        {
            return Result.Failure<IssuedPolicy>(snapshot.Error!);
        }

        Result<PolicyAggregate> aggregate = PolicyAggregate.Register(
            draft,
            PolicyContent.FromDraft(draft),
            snapshot.Value,
            description,
            createdBy,
            _clock.Now);
        if (aggregate.IsFailure)
        {
            return Result.Failure<IssuedPolicy>(aggregate.Error!);
        }

        Result written = await _repository.AddAsync(aggregate.Value, cancellationToken);
        return written.IsFailure ? Result.Failure<IssuedPolicy>(written.Error!) : Result.Success(aggregate.Value.Policy);
    }

    /// <summary>The first blocking finding of a report, as the failure of the request.</summary>
    /// <param name="report">The report.</param>
    /// <param name="fallback">The code of the failure when no finding names it.</param>
    /// <returns>The failure.</returns>
    internal static Error FirstStop(PolicyValidationReport report, string fallback)
    {
        ArgumentNullException.ThrowIfNull(report);

        PolicyIssue? issue = report.Issues.FirstOrDefault(finding => finding.Level != ValidationLevel.Warn);
        return issue is null
            ? Error.Of(fallback, "The resulting version breaks a rule of an issued policy.")
            : new Error(issue.Code, issue.Subject is null
                ? "The resulting version breaks a rule of an issued policy."
                : $"The resulting version breaks a rule of an issued policy: {issue.Subject}.");
    }
}
