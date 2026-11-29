using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Infrastructure.Mock.Registry.Seed;

/// <summary>
/// One policy of the seeded registry: the content of its first version, the moments that describe it, and
/// the amendments it has undergone (docs/phase2-domain.md §5).
/// </summary>
/// <remarks>
/// <para>
/// The seed is written as content and moments rather than as a file, so that it is stored the way every
/// other policy is: the record is replayed as an issued draft through the phase-1 rules, priced by the
/// engine and written by the registry use cases. A file in the repository could drift from the model and
/// would be refused at the first load; a content cannot.
/// </para>
/// <para>
/// The moments are relative to the day the seed is installed, so the registry reads as a live book —
/// policies in force, one not yet effective, one cancelled — whenever the pilot is opened.
/// </para>
/// </remarks>
internal sealed record SeedPolicy
{
    /// <summary>The identity of the policy; fixed, so the same seed is the same registry.</summary>
    public required Guid PolicyId { get; init; }

    /// <summary>The six-digit sequence of the policy and quote numbers.</summary>
    public required int Sequence { get; init; }

    /// <summary>The line of the policy.</summary>
    public required string LobCode { get; init; }

    /// <summary>The first day of cover.</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The last day of cover.</summary>
    public required DateOnly ExpirationDate { get; init; }

    /// <summary>The moment the quote was created.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>The moment the policy was bound.</summary>
    public required DateTimeOffset BoundAt { get; init; }

    /// <summary>The moment the policy was issued.</summary>
    public required DateTimeOffset IssuedAt { get; init; }

    /// <summary>The policy form, for a line that sells one.</summary>
    public PolicyForm? Form { get; init; }

    /// <summary>The content of version 1.</summary>
    public required PolicyContent Content { get; init; }

    /// <summary>The amendment the policy has undergone, or <see langword="null"/> for an unamended policy.</summary>
    public SeedEndorsement? Endorsement { get; init; }

    /// <summary>The cancellation the policy records, or <see langword="null"/> for a policy that is still in force.</summary>
    public SeedCancellation? Cancellation { get; init; }

    /// <summary>The registry record the content is replayed against.</summary>
    /// <param name="catalogVersion">The catalog version the policy is pinned to.</param>
    /// <returns>The record of the policy as it was issued, or the reason its term is not a term.</returns>
    internal Result<IssuedPolicy> Record(int catalogVersion)
    {
        Result<PolicyTerm> term = PolicyTerm.Create(EffectiveDate, ExpirationDate);
        if (term.IsFailure)
        {
            return Result.Failure<IssuedPolicy>(term.Error!);
        }

        return Result.Success(new IssuedPolicy
        {
            PolicyId = PolicyId,
            PolicyNumber = PolicyNumberFormat.PolicyNumber(LobCode, BoundAt.Year, Sequence),
            QuoteNumber = PolicyNumberFormat.QuoteNumber(LobCode, CreatedAt.Year, Sequence),
            LobCode = LobCode,
            CatalogVersion = catalogVersion,
            CurrencyCode = "EUR",
            JurisdictionCode = "LV",
            Form = Form,
            Term = term.Value,
            BoundAt = BoundAt,
            IssuedAt = IssuedAt,
            Status = PolicyStatus.Issued,
            CurrentVersionNumber = 1,
            CreatedAt = CreatedAt,
            UpdatedAt = IssuedAt,
        });
    }
}

/// <summary>An amendment a seeded policy has undergone: the item, the reason and the resulting content.</summary>
internal sealed record SeedEndorsement
{
    /// <summary>The kind of thing the item changes.</summary>
    public required EndorsementChangeType ChangeType { get; init; }

    /// <summary>What happened to it.</summary>
    public required EndorsementAction Action { get; init; }

    /// <summary>The coverage, party or object the item names.</summary>
    public required Guid TargetId { get; init; }

    /// <summary>The sentence the version history shows for the change.</summary>
    public required string Description { get; init; }

    /// <summary>Why the policy was amended.</summary>
    public required PolicyChangeReason Reason { get; init; }

    /// <summary>The content of the version the endorsement writes.</summary>
    public required PolicyContent Content { get; init; }
}

/// <summary>A cancellation a seeded policy records.</summary>
internal sealed record SeedCancellation
{
    /// <summary>Why the policy was cancelled.</summary>
    public required PolicyChangeReason Reason { get; init; }

    /// <summary>The sentence the journal shows for the cancellation.</summary>
    public required string Description { get; init; }
}
