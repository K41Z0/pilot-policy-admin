namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The canonical form of a registry policy: identity, status, versions and the journal, as one file
/// (docs/phase2-domain.md §11).
/// </summary>
/// <remarks>
/// <para>
/// A policy file is the document of a policy in the registry, and the unit the store keeps: the store holds
/// versions and transactions under whatever keys it likes, but they are written together and this is their
/// single format. It is the phase-1 document with the history blocks added, so a reader who knows the policy
/// document already knows the parties, the objects, the coverages, the underwriting and the premium of a
/// version.
/// </para>
/// <para>
/// The change of the format is major: <c>schemaVersion</c> is <c>"2.0"</c>, the status enum gained
/// <c>CANCELLED</c>, and the history blocks are new. A 1.x document is a quote or a policy of phase 1 and is
/// not reinterpreted as a registry file, and a 2.x one is read by the strict reader of
/// <see cref="PolicyFileDocumentReader"/>.
/// </para>
/// </remarks>
public sealed record PolicyFileDocument
{
    /// <summary>The version of this format, <c>2.0</c>.</summary>
    public required string SchemaVersion { get; init; }

    /// <summary>The registry record: identity, line, term, status and cancellation.</summary>
    public required PolicyFileHeader Policy { get; init; }

    /// <summary>The versions of the policy, in the order they were written.</summary>
    public required IReadOnlyList<PolicyFileVersion> Versions { get; init; }

    /// <summary>The journal of the policy, in the order it was written.</summary>
    public required IReadOnlyList<PolicyFileTransaction> Transactions { get; init; }
}

/// <summary>The registry record of the file: everything about the policy that is not a version.</summary>
public sealed record PolicyFileHeader
{
    public required Guid PolicyId { get; init; }

    public required string PolicyNumber { get; init; }

    public required string QuoteNumber { get; init; }

    public required string LobCode { get; init; }

    public required int CatalogVersion { get; init; }

    public required string CurrencyCode { get; init; }

    public required string JurisdictionCode { get; init; }

    /// <summary><c>HO-2</c>, <c>HO-3</c> or <c>HO-5</c> for a homeowners policy.</summary>
    public string? PolicyFormCode { get; init; }

    /// <summary><c>ISSUED</c> or <c>CANCELLED</c>.</summary>
    public required string Status { get; init; }

    /// <summary>The highest version number the file holds.</summary>
    public required int CurrentVersionNumber { get; init; }

    /// <summary>The term of the policy.</summary>
    public required PolicyFileTerm Term { get; init; }

    public required DateTimeOffset BoundAt { get; init; }

    public required DateTimeOffset IssuedAt { get; init; }

    /// <summary>The cancellation block, present exactly when the status is <c>CANCELLED</c>.</summary>
    public PolicyFileCancellation? Cancellation { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>The term of a policy: the first and the last day of cover.</summary>
public sealed record PolicyFileTerm
{
    public required DateOnly EffectiveDate { get; init; }

    public required DateOnly ExpirationDate { get; init; }
}

/// <summary>One version of the policy: its dates, its content and its premium.</summary>
public sealed record PolicyFileVersion
{
    public required Guid VersionId { get; init; }

    public required int VersionNumber { get; init; }

    /// <summary>The transaction that created it.</summary>
    public required Guid TransactionId { get; init; }

    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The days of the policy term: the denominator of the version's ratio.</summary>
    public required int TermDays { get; init; }

    /// <summary>The days this version prices.</summary>
    public required int PeriodDays { get; init; }

    public required int CatalogVersion { get; init; }

    /// <summary>The plan of a line that sells plans; part of the priced content.</summary>
    public string? PlanCode { get; init; }

    public required IReadOnlyList<PolicyDocumentParty> Parties { get; init; }

    public required IReadOnlyList<PolicyDocumentObject> Objects { get; init; }

    public required IReadOnlyList<PolicyDocumentCoverage> Coverages { get; init; }

    public required PolicyDocumentUnderwriting Underwriting { get; init; }

    /// <summary>The full-term snapshot and the amount of this version's period.</summary>
    public required PolicyFilePremium Premium { get; init; }

    public required string CreatedBy { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// The premium of a version: the phase-1 snapshot of the whole term, and the amount the version prices.
/// </summary>
/// <remarks>
/// There is no per-row proration in the file, and that is deliberate: a second rounding point would break
/// the sum, and the period amount is one rounding of the snapshot's total
/// (docs/phase2-domain.md §9.1, §11).
/// </remarks>
public sealed record PolicyFilePremium
{
    /// <summary>The rating snapshot of the version's content for the whole term.</summary>
    public required PolicyDocumentPremium FullTerm { get; init; }

    /// <summary>The amount the version prices for the days it covers.</summary>
    public required decimal VersionPremium { get; init; }
}

/// <summary>One entry of the journal of the policy.</summary>
public sealed record PolicyFileTransaction
{
    public required Guid TransactionId { get; init; }

    public required int Sequence { get; init; }

    /// <summary><c>NEW_BUSINESS</c>, <c>ENDORSEMENT</c> or <c>CANCELLATION</c>.</summary>
    public required string Type { get; init; }

    public required DateOnly TransactionDate { get; init; }

    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The signed change: positive charged, negative refunded.</summary>
    public required decimal PremiumChange { get; init; }

    public required string Description { get; init; }

    /// <summary>The version the entry created; absent for a cancellation.</summary>
    public int? VersionNumber { get; init; }

    /// <summary>The change set, for an endorsement.</summary>
    public PolicyFileEndorsement? Endorsement { get; init; }

    /// <summary>The reason, for a cancellation.</summary>
    public PolicyFileCancellation? Cancellation { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required string CreatedBy { get; init; }
}

/// <summary>The change set of an endorsement entry.</summary>
public sealed record PolicyFileEndorsement
{
    public required Guid EndorsementId { get; init; }

    public required DateOnly EffectiveDate { get; init; }

    /// <summary><c>INSURED_REQUEST</c>, <c>DATA_CORRECTION</c>, <c>UNDERWRITER</c> or <c>OTHER</c>.</summary>
    public string? ReasonCode { get; init; }

    public string? ReasonText { get; init; }

    public required IReadOnlyList<PolicyFileEndorsementItem> Items { get; init; }

    public required DateTimeOffset AppliedAt { get; init; }
}

/// <summary>One change of an endorsement: what kind, what happened, which identity.</summary>
public sealed record PolicyFileEndorsementItem
{
    /// <summary><c>COVERAGE</c>, <c>LIMIT</c>, <c>DEDUCTIBLE</c>, <c>DRIVER</c> or <c>OBJECT</c>.</summary>
    public required string ChangeType { get; init; }

    /// <summary><c>ADD</c>, <c>REMOVE</c> or <c>MODIFY</c>.</summary>
    public required string Action { get; init; }

    public required Guid TargetId { get; init; }

    public required string Description { get; init; }
}

/// <summary>The reason a policy was cancelled.</summary>
public sealed record PolicyFileCancellation
{
    public required DateTimeOffset CancelledAt { get; init; }

    /// <summary>The day cover ends.</summary>
    public required DateOnly EffectiveDate { get; init; }

    public required string ReasonCode { get; init; }

    public string? ReasonText { get; init; }
}
