using System.Text.Json.Nodes;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The canonical JSON form of one policy (docs/policy-schema-v1.json, docs/policy-document.md).
/// </summary>
/// <remarks>
/// <para>
/// The wire model of the application: this is the only place with the shape of the exported document, and it
/// is deliberately separate from the domain (ARCHITECTURE.md §3.3). A domain type can change without
/// changing the document, and the document can gain a field without an entity growing one.
/// </para>
/// <para>
/// Every member is a value of the document and nothing is computed here: the builder produces the whole
/// document, the serializer writes it, and neither the premium nor a moment is stored twice. The fields that
/// are absent at some status — the policy number before bind, the issue moment before issue — are nullable
/// and are not written when they are null.
/// </para>
/// </remarks>
public sealed record PolicyDocument
{
    /// <summary>The version of this format, <c>1.0</c>.</summary>
    public required string SchemaVersion { get; init; }

    /// <summary>Identity, lifecycle, line, term and the open referrals.</summary>
    public required PolicyDocumentHeader Policy { get; init; }

    /// <summary>Every party in the roles it holds.</summary>
    public required IReadOnlyList<PolicyDocumentParty> Parties { get; init; }

    /// <summary>The subject of insurance, with the details of its kind.</summary>
    public required IReadOnlyList<PolicyDocumentObject> Objects { get; init; }

    /// <summary>The selected coverages with their limits and deductibles.</summary>
    public required IReadOnlyList<PolicyDocumentCoverage> Coverages { get; init; }

    /// <summary>The answers to the questions of the catalog version.</summary>
    public required PolicyDocumentUnderwriting Underwriting { get; init; }

    /// <summary>The rating snapshot the document was built from.</summary>
    public required PolicyDocumentPremium Premium { get; init; }

    /// <summary>The moments of creation and of the last change.</summary>
    public required PolicyDocumentAudit Audit { get; init; }
}

/// <summary>The identity, the lifecycle position and the term of the policy.</summary>
public sealed record PolicyDocumentHeader
{
    public required Guid PolicyId { get; init; }

    public required string QuoteNumber { get; init; }

    /// <summary>The policy number, from bind onward.</summary>
    public string? PolicyNumber { get; init; }

    /// <summary><c>QUOTE</c>, <c>BOUND</c> or <c>ISSUED</c>.</summary>
    public required string Status { get; init; }

    public required string LobCode { get; init; }

    public required int CatalogVersion { get; init; }

    /// <summary>The plan of a line that sells plans.</summary>
    public string? PlanCode { get; init; }

    /// <summary><c>HO-2</c>, <c>HO-3</c> or <c>HO-5</c> for a homeowners policy.</summary>
    public string? PolicyFormCode { get; init; }

    public required string JurisdictionCode { get; init; }

    public required string Currency { get; init; }

    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The day after the last day of cover: the term is <c>[effective, expiration)</c>.</summary>
    public required DateOnly ExpirationDate { get; init; }

    public required DateOnly QuoteDate { get; init; }

    /// <summary>The moment of the bind, from bind onward.</summary>
    public DateTimeOffset? BoundAt { get; init; }

    /// <summary>The moment of the issue, from issue onward.</summary>
    public DateTimeOffset? IssuedAt { get; init; }

    /// <summary>The open underwriting referrals: the policy stays a quote while the list is not empty.</summary>
    public required IReadOnlyList<string> ReferralReasons { get; init; }
}

/// <summary>A party of the policy in the roles it holds.</summary>
public sealed record PolicyDocumentParty
{
    public required Guid PartyId { get; init; }

    /// <summary><c>INDIVIDUAL</c> or <c>ORGANIZATION</c>.</summary>
    public required string PartyType { get; init; }

    /// <summary>The roles, for example <c>NAMED_INSURED</c> and <c>DRIVER</c>.</summary>
    public required IReadOnlyList<string> Roles { get; init; }

    public string? FullName { get; init; }

    public string? LegalName { get; init; }

    public string? Identifier { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public PolicyDocumentAddress? Address { get; init; }

    public string? LicenseNumber { get; init; }

    public string? LicenseCountry { get; init; }

    public DateOnly? LicenseSince { get; init; }

    public string? VatNumber { get; init; }
}

/// <summary>A postal address of a party or of a property location.</summary>
public sealed record PolicyDocumentAddress
{
    public required string Country { get; init; }

    public required string City { get; init; }

    public required string Street { get; init; }

    public required string PostalCode { get; init; }
}

/// <summary>The subject of insurance, with the details of its kind in <see cref="Details"/>.</summary>
public sealed record PolicyDocumentObject
{
    public required Guid ObjectId { get; init; }

    /// <summary><c>VEHICLE</c>, <c>PROPERTY_LOCATION</c> or <c>TRIP</c>.</summary>
    public required string ObjectType { get; init; }

    public string? ExternalRef { get; init; }

    public decimal? SumInsured { get; init; }

    /// <summary>The details of the subject, typed by <see cref="ObjectType"/>.</summary>
    public required JsonObject Details { get; init; }
}

/// <summary>A selected coverage with its limits and deductibles.</summary>
public sealed record PolicyDocumentCoverage
{
    public required Guid CoverageId { get; init; }

    public required string CoverageCode { get; init; }

    /// <summary>The English name of the coverage at the moment it was chosen.</summary>
    public string? NameSnapshot { get; init; }

    /// <summary><c>LIABILITY</c>, <c>PROPERTY</c>, <c>MEDICAL</c>, <c>FINANCIAL</c> or <c>ASSISTANCE</c>.</summary>
    public required string Category { get; init; }

    /// <summary><c>OBJECT</c> or <c>POLICY</c>.</summary>
    public required string AppliesTo { get; init; }

    public Guid? ObjectId { get; init; }

    /// <summary><c>ACTIVE</c> or <c>REMOVED</c>.</summary>
    public required string Status { get; init; }

    public DateTimeOffset? SelectedAt { get; init; }

    /// <summary><c>ALL_RISK</c> or <c>NAMED_PERILS</c>: the cause of loss of the property form.</summary>
    public string? PerilBasis { get; init; }

    public required IReadOnlyList<PolicyDocumentLimit> Limits { get; init; }

    public IReadOnlyList<PolicyDocumentDeductible> Deductibles { get; init; } = [];
}

/// <summary>One limit of a coverage, with the derivation where its amount comes from another coverage.</summary>
public sealed record PolicyDocumentLimit
{
    public required string Scope { get; init; }

    public required decimal Amount { get; init; }

    public PolicyDocumentDerivation? DerivedFrom { get; init; }
}

/// <summary>The coverage and the percentage a derived limit comes from.</summary>
public sealed record PolicyDocumentDerivation
{
    public required string CoverageCode { get; init; }

    public required decimal Percent { get; init; }
}

/// <summary>One deductible of a coverage.</summary>
public sealed record PolicyDocumentDeductible
{
    public required string Type { get; init; }

    public required decimal Amount { get; init; }

    public required string Basis { get; init; }

    /// <summary>The group of a deductible that is chosen once for the policy.</summary>
    public string? Group { get; init; }
}

/// <summary>The underwriting answers of the document.</summary>
public sealed record PolicyDocumentUnderwriting
{
    public required IReadOnlyList<PolicyDocumentAnswer> Answers { get; init; }
}

/// <summary>One answer, with the version of the question it answered.</summary>
public sealed record PolicyDocumentAnswer
{
    public required string QuestionCode { get; init; }

    public required int QuestionVersion { get; init; }

    public Guid? ObjectId { get; init; }

    public Guid? PartyId { get; init; }

    /// <summary>The answer as the question's type requires: a boolean, a number, a string, a list, or a period.</summary>
    public required JsonNode Value { get; init; }

    public required DateTimeOffset AnsweredAt { get; init; }
}

/// <summary>The rating snapshot: rows, adjustments and the totals that follow from them.</summary>
public sealed record PolicyDocumentPremium
{
    public required Guid SnapshotId { get; init; }

    public required string EngineVersion { get; init; }

    public required IReadOnlyList<PolicyDocumentPremiumRow> Rows { get; init; }

    public required IReadOnlyList<PolicyDocumentAdjustment> Adjustments { get; init; }

    public required decimal Net { get; init; }

    public required decimal Fees { get; init; }

    public required decimal TaxRate { get; init; }

    public required decimal Tax { get; init; }

    public required decimal Total { get; init; }

    public required bool MinimumPremiumApplied { get; init; }
}

/// <summary>The premium of one selected coverage, with everything a reader needs to recompute it.</summary>
public sealed record PolicyDocumentPremiumRow
{
    public required string CoverageCode { get; init; }

    public Guid? ObjectId { get; init; }

    public required string RateType { get; init; }

    public required decimal RateValue { get; init; }

    public required decimal ExposureUnits { get; init; }

    public required decimal Base { get; init; }

    public required IReadOnlyList<PolicyDocumentAppliedFactor> FactorsApplied { get; init; }

    public required decimal LimitMultiplier { get; init; }

    public required decimal DeductibleMultiplier { get; init; }

    public required decimal Premium { get; init; }
}

/// <summary>One factor as the premium row applied it.</summary>
public sealed record PolicyDocumentAppliedFactor
{
    public required string Code { get; init; }

    public required string BandKey { get; init; }

    public required decimal Multiplier { get; init; }
}

/// <summary>The minimum-premium supplement or a fee of the line.</summary>
public sealed record PolicyDocumentAdjustment
{
    public required string Code { get; init; }

    public required string Label { get; init; }

    public required string Kind { get; init; }

    public required decimal Amount { get; init; }
}

/// <summary>The moments the document records.</summary>
public sealed record PolicyDocumentAudit
{
    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}
