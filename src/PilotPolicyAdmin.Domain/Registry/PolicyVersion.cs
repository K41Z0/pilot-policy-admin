using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// One state of a policy between two effective dates: a full snapshot of its content and the premium
/// that applies to the days it prices (docs/phase2-domain.md §3.2, §6).
/// </summary>
/// <remarks>
/// <para>
/// A version is written once and read for the rest of the policy's life: there is no update, no replace
/// and no delete. A mistake is corrected by an endorsement that produces the next version, and both stay
/// visible — the audit trail is the product.
/// </para>
/// <para>
/// The premium is stored, not derived at read time: <see cref="FullTermPremium"/> is the engine's output for
/// the version's selections and the whole term, and <see cref="VersionPremium"/> is that total reduced by
/// the ratio of the days this version prices. Both are computed by the factory and checked when a stored
/// version is read back, so a version cannot carry an amount its own days do not explain
/// (docs/phase2-domain.md §10.2).
/// </para>
/// <para>
/// A version has no status of its own: it is not yet effective, in force, or superseded by a later version,
/// and those are readings of its effective date (docs/phase2-domain.md §4.4), not stored states.
/// </para>
/// </remarks>
public sealed record PolicyVersion
{
    /// <summary>The identity of the version.</summary>
    public required Guid VersionId { get; init; }

    /// <summary>The policy the version belongs to.</summary>
    public required Guid PolicyId { get; init; }

    /// <summary>The number of the version, contiguous from 1.</summary>
    public required int VersionNumber { get; init; }

    /// <summary>The transaction that created it; one version per transaction.</summary>
    public required Guid TransactionId { get; init; }

    /// <summary>The day this version takes effect.</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The days of the policy term: the denominator of every ratio.</summary>
    public required int TermDays { get; init; }

    /// <summary>The days this version prices: from its effective date to the end of the term.</summary>
    public required int PeriodDays { get; init; }

    /// <summary>The catalog version the snapshot was priced with; the policy's pinned version.</summary>
    public required int CatalogVersion { get; init; }

    /// <summary>The content of the policy in this version.</summary>
    public required PolicyContent Content { get; init; }

    /// <summary>The rating snapshot of the content for the whole term.</summary>
    public required PremiumSnapshot FullTermPremium { get; init; }

    /// <summary>The premium of the days this version prices.</summary>
    public required decimal VersionPremium { get; init; }

    /// <summary>Who applied the change that produced the version.</summary>
    public required string CreatedBy { get; init; }

    /// <summary>The moment the version was written.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// Writes a version: the number, the effective date and the days are the policy's and the premium is
    /// the period amount of the snapshot.
    /// </summary>
    /// <param name="versionId">The identity of the version.</param>
    /// <param name="policy">The registry record the version belongs to.</param>
    /// <param name="versionNumber">The number of the version.</param>
    /// <param name="transactionId">The transaction that creates it.</param>
    /// <param name="effectiveDate">The day the version takes effect.</param>
    /// <param name="content">The content of the policy in this version.</param>
    /// <param name="fullTermPremium">The snapshot of the content for the whole term.</param>
    /// <param name="createdBy">Who applied the change.</param>
    /// <param name="createdAt">The moment the version is written.</param>
    /// <returns>The version, or the first reason it cannot be written.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static Result<PolicyVersion> Write(
        Guid versionId,
        IssuedPolicy policy,
        int versionNumber,
        Guid transactionId,
        DateOnly effectiveDate,
        PolicyContent content,
        PremiumSnapshot fullTermPremium,
        string createdBy,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fullTermPremium);

        if (versionId == Guid.Empty || transactionId == Guid.Empty)
        {
            return Result.Failure<PolicyVersion>(Error.Of(
                RegistryRuleCodes.VersionNumberInvalid,
                "A version and the transaction that creates it carry an identity."));
        }

        if (versionNumber < 1)
        {
            return Result.Failure<PolicyVersion>(Error.Of(
                RegistryRuleCodes.VersionNumberInvalid,
                "A version number starts at 1."));
        }

        if (content.Parties.Count == 0 || content.Objects.Count == 0 || content.Coverages.Count == 0)
        {
            return Result.Failure<PolicyVersion>(Error.Of(
                RegistryRuleCodes.VersionContentIncomplete,
                "A version holds at least one party, one insured object and one coverage."));
        }

        if (string.IsNullOrWhiteSpace(createdBy) || createdAt == default)
        {
            return Result.Failure<PolicyVersion>(Error.Of(
                RegistryRuleCodes.VersionContentIncomplete,
                "A version records who wrote it and when."));
        }

        Result days = CheckEffectiveDate(policy, effectiveDate);
        if (days.IsFailure)
        {
            return Result.Failure<PolicyVersion>(days.Error!);
        }

        int termDays = policy.Term.Days;
        int periodDays = policy.Term.DaysToExpiration(effectiveDate);

        return Result.Success(new PolicyVersion
        {
            VersionId = versionId,
            PolicyId = policy.PolicyId,
            VersionNumber = versionNumber,
            TransactionId = transactionId,
            EffectiveDate = effectiveDate,
            TermDays = termDays,
            PeriodDays = periodDays,
            CatalogVersion = policy.CatalogVersion,
            Content = content,
            FullTermPremium = fullTermPremium,
            VersionPremium = PremiumPeriod.VersionPremium(fullTermPremium.Total, periodDays, termDays),
            CreatedBy = createdBy,
            CreatedAt = createdAt,
        });
    }

    /// <summary>
    /// Rebuilds a version from a stored policy file, and refuses one whose stored amounts its own days do
    /// not explain (docs/phase2-domain.md §11).
    /// </summary>
    /// <param name="versionId">The identity of the version.</param>
    /// <param name="policy">The registry record the version belongs to.</param>
    /// <param name="versionNumber">The number the file records.</param>
    /// <param name="transactionId">The transaction the file records.</param>
    /// <param name="effectiveDate">The day the version takes effect.</param>
    /// <param name="termDays">The days of the term the file records.</param>
    /// <param name="periodDays">The days the version prices, as the file records them.</param>
    /// <param name="catalogVersion">The catalog version the file records.</param>
    /// <param name="content">The content of the version.</param>
    /// <param name="fullTermPremium">The snapshot the file records.</param>
    /// <param name="versionPremium">The period amount the file records.</param>
    /// <param name="createdBy">Who wrote the version.</param>
    /// <param name="createdAt">The moment the version was written.</param>
    /// <returns>The version, or the first reason the stored numbers do not add up.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static Result<PolicyVersion> Rehydrate(
        Guid versionId,
        IssuedPolicy policy,
        int versionNumber,
        Guid transactionId,
        DateOnly effectiveDate,
        int termDays,
        int periodDays,
        int catalogVersion,
        PolicyContent content,
        PremiumSnapshot fullTermPremium,
        decimal versionPremium,
        string createdBy,
        DateTimeOffset createdAt)
    {
        Result<PolicyVersion> written = Write(
            versionId,
            policy,
            versionNumber,
            transactionId,
            effectiveDate,
            content,
            fullTermPremium,
            createdBy,
            createdAt);
        if (written.IsFailure)
        {
            return written;
        }

        PolicyVersion version = written.Value;
        if (catalogVersion != version.CatalogVersion)
        {
            return Result.Failure<PolicyVersion>(Error.Of(
                RegistryRuleCodes.VersionCatalogMismatch,
                $"The version is priced with catalog {catalogVersion}; the policy is pinned to {version.CatalogVersion}."));
        }

        if (termDays != version.TermDays || periodDays != version.PeriodDays)
        {
            return Result.Failure<PolicyVersion>(Error.Of(
                RegistryRuleCodes.VersionPremiumMismatch,
                $"The version records {periodDays} days of {termDays}; its effective date prices {version.PeriodDays} of {version.TermDays}."));
        }

        if (versionPremium != version.VersionPremium)
        {
            return Result.Failure<PolicyVersion>(Error.Of(
                RegistryRuleCodes.VersionPremiumMismatch,
                $"The version premium {versionPremium} is not the period amount of its snapshot {version.VersionPremium}."));
        }

        return Result.Success(version);
    }

    /// <summary>The days from a day to the end of the term, as this version prices them.</summary>
    /// <param name="day">The day.</param>
    /// <returns>The unearned premium of the version at that day, rounded once.</returns>
    public decimal UnearnedPremium(DateOnly day) =>
        PremiumPeriod.Unearned(VersionPremium, PeriodDays, ExpirationDate, day);

    /// <summary>The day after the last day this version prices.</summary>
    private DateOnly ExpirationDate => EffectiveDate.AddDays(PeriodDays);

    /// <summary>Whether the version can take effect on the day its policy allows.</summary>
    private static Result CheckEffectiveDate(IssuedPolicy policy, DateOnly effectiveDate)
    {
        if (effectiveDate < policy.Term.EffectiveDate || effectiveDate >= policy.Term.ExpirationDate)
        {
            return Result.Failure(Error.Of(
                RegistryRuleCodes.VersionEffectiveDateInvalid,
                $"The version takes effect on {effectiveDate}, outside the term of the policy."));
        }

        return Result.Success();
    }
}
