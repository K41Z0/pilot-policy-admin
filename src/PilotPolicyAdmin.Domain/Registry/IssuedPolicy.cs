using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// A policy in the registry: the record of a contract that has been issued, with its identity, its term,
/// its status and — when it was cancelled — the block that says why (docs/phase2-domain.md §3.1).
/// </summary>
/// <remarks>
/// <para>
/// The registry record is not the draft. A draft is a policy being written and is edited by the wizard;
/// this record exists only after issue, holds the fields the contract fixes, and changes in exactly two
/// ways: an endorsement raises <see cref="CurrentVersionNumber"/>, and a cancellation sets
/// <see cref="Status"/> to <see cref="PolicyStatus.Cancelled"/> and writes <see cref="Cancellation"/>.
/// Both are produced by <see cref="PolicyAggregate"/>, which is the unit of consistency behind it.
/// </para>
/// <para>
/// The named insured is deliberately not here: the parties live in each version, and the rule that exactly
/// one party holds <see cref="PartyRoles.NamedInsured"/> is checked on every version. The registry row
/// reads the name from the current version, so a name can never disagree with the contract it belongs to.
/// </para>
/// <para>
/// The record is a snapshot of the identity, not a mutable entity: the aggregate replaces it, and nothing
/// in the application mutates it in place.
/// </para>
/// </remarks>
public sealed record IssuedPolicy
{
    /// <summary>The identity of the policy; never reused, never changed.</summary>
    public required Guid PolicyId { get; init; }

    /// <summary>The number assigned at issue, for example <c>AUTO-2026-000417</c>; unique in the registry.</summary>
    public required string PolicyNumber { get; init; }

    /// <summary>The quote number of phase 1, kept for traceability.</summary>
    public required string QuoteNumber { get; init; }

    /// <summary>The line of the policy; one policy, one line.</summary>
    public required string LobCode { get; init; }

    /// <summary>The catalog version the whole term is priced with, pinned at issue.</summary>
    public required int CatalogVersion { get; init; }

    /// <summary>The currency of the policy, as an ISO 4217 code.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>The jurisdiction whose requirements apply, as an ISO 3166-1 alpha-2 code.</summary>
    public required string JurisdictionCode { get; init; }

    /// <summary>The policy form of a homeowners policy; absent for a line that has none.</summary>
    public PolicyForm? Form { get; init; }

    /// <summary>The term: fixed at issue, never changed by an endorsement.</summary>
    public required PolicyTerm Term { get; init; }

    /// <summary>The moment the policy was bound.</summary>
    public required DateTimeOffset BoundAt { get; init; }

    /// <summary>The moment the policy was issued.</summary>
    public required DateTimeOffset IssuedAt { get; init; }

    /// <summary>The lifecycle position: issued, or cancelled and terminal.</summary>
    public required PolicyStatus Status { get; init; }

    /// <summary>The highest version number written; a policy always has at least version 1.</summary>
    public required int CurrentVersionNumber { get; init; }

    /// <summary>The block a cancelled policy records; present exactly when the status is cancelled.</summary>
    public PolicyCancellation? Cancellation { get; init; }

    /// <summary>The moment the quote was created.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>The moment of the last change of the record.</summary>
    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>The day the quote was created, which the phase-1 aggregate records as a calendar day.</summary>
    public DateOnly QuoteDate => DateOnly.FromDateTime(CreatedAt.UtcDateTime);

    /// <summary>
    /// Writes the registry record of a policy the phase-1 aggregate has issued.
    /// </summary>
    /// <param name="draft">The draft, at the status <see cref="PolicyStatus.Issued"/>.</param>
    /// <param name="at">The moment the record is written.</param>
    /// <returns>The record, or the first reason the draft is not a registry policy.</returns>
    /// <exception cref="ArgumentNullException">The draft is null.</exception>
    public static Result<IssuedPolicy> Register(Policy draft, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(draft);

        if (draft.Status != PolicyStatus.Issued)
        {
            return Result.Failure<IssuedPolicy>(Error.Of(
                RegistryRuleCodes.NotIssued,
                $"The policy {draft.QuoteNumber} is {draft.Status}; only an issued policy enters the registry."));
        }

        if (draft.PolicyNumber is not { } policyNumber)
        {
            return Result.Failure<IssuedPolicy>(Error.Of(
                RegistryRuleCodes.VersionContentIncomplete,
                "An issued policy records its policy number."));
        }

        if (draft.BoundAt is not { } boundAt || draft.IssuedAt is not { } issuedAt)
        {
            return Result.Failure<IssuedPolicy>(Error.Of(
                RegistryRuleCodes.VersionContentIncomplete,
                "An issued policy records the moments of its bind and its issue."));
        }

        Result<PolicyTerm> term = PolicyTerm.Create(draft.EffectiveDate, draft.ExpirationDate);
        if (term.IsFailure)
        {
            return Result.Failure<IssuedPolicy>(term.Error!);
        }

        return Result.Success(new IssuedPolicy
        {
            PolicyId = draft.PolicyId,
            PolicyNumber = policyNumber,
            QuoteNumber = draft.QuoteNumber,
            LobCode = draft.LobCode,
            CatalogVersion = draft.CatalogVersion,
            CurrencyCode = draft.Currency,
            JurisdictionCode = draft.JurisdictionCode,
            Form = draft.Form,
            Term = term.Value,
            BoundAt = boundAt,
            IssuedAt = issuedAt,
            Status = PolicyStatus.Issued,
            CurrentVersionNumber = 1,
            CreatedAt = draft.CreatedAt,
            UpdatedAt = at,
        });
    }

    /// <summary>Whether the policy is issued and the day falls inside its term.</summary>
    /// <param name="today">The day the registry is read on.</param>
    public bool IsInForce(DateOnly today) => Status == PolicyStatus.Issued && Term.Contains(today);

    /// <summary>How the policy reads on a day (docs/phase2-domain.md §4.3).</summary>
    /// <param name="today">The day the registry is read on.</param>
    public PolicyReading Read(DateOnly today) => Status switch
    {
        PolicyStatus.Cancelled => PolicyReading.Cancelled,
        _ => Term.Contains(today)
            ? PolicyReading.InForce
            : today < Term.EffectiveDate ? PolicyReading.NotYetEffective : PolicyReading.TermEnded,
    };

    /// <summary>The same record with a cancellation, as the aggregate writes it.</summary>
    /// <param name="cancellation">The block the cancellation records.</param>
    /// <param name="at">The moment the record changed.</param>
    internal IssuedPolicy WithCancellation(PolicyCancellation cancellation, DateTimeOffset at) =>
        this with
        {
            Status = PolicyStatus.Cancelled,
            Cancellation = cancellation,
            UpdatedAt = at,
        };

    /// <summary>The same record after a version was written.</summary>
    /// <param name="versionNumber">The number of the version just written.</param>
    /// <param name="at">The moment the record changed.</param>
    internal IssuedPolicy WithVersion(int versionNumber, DateTimeOffset at) =>
        this with
        {
            CurrentVersionNumber = versionNumber,
            UpdatedAt = at,
        };
}
