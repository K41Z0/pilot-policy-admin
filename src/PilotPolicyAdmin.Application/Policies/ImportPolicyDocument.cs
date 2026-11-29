using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Reads a policy document as untrusted input and rebuilds the policy it describes
/// (docs/policy-document.md §6).
/// </summary>
/// <remarks>
/// <para>
/// The steps are the ones the document prescribes, in order: parse, check the shape, check the schema
/// version, check the catalog, rebuild the draft, run the rules of its status, and re-rate the selections
/// against the premium the file records. A file that passes all of them is a policy and not a picture of
/// one — which is what makes it safe to continue editing it.
/// </para>
/// <para>
/// The importer is deliberately strict: a member it does not know, a version it does not read, a catalog
/// the application does not carry or a premium that does not follow from the selections is refused by its
/// code, never repaired. Repairing would mean guessing what the writer meant, and a policy is not a guess.
/// </para>
/// </remarks>
public sealed class ImportPolicyDocument
{
    /// <summary>The major version of the document format this application reads.</summary>
    private const int SupportedMajorVersion = 1;

    /// <summary>The tolerance of a re-rating comparison, in the currency of the policy.</summary>
    private const decimal PremiumTolerance = 0.01m;

    private readonly ILineCatalog _catalog;
    private readonly IRatingService _rating;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the line of the document is read from.</param>
    /// <param name="rating">The service that re-prices the document.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public ImportPolicyDocument(ILineCatalog catalog, IRatingService rating)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rating);

        _catalog = catalog;
        _rating = rating;
    }

    /// <summary>Reads the document and rebuilds its policy.</summary>
    /// <param name="documentJson">The text of the file.</param>
    /// <returns>The policy, or the step of the import that refused the file.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public Result<Policy> Execute(string documentJson)
    {
        ArgumentNullException.ThrowIfNull(documentJson);

        Result<PolicyDocument> parsed = PolicyDocumentJson.Deserialize(documentJson);
        if (parsed.IsFailure)
        {
            return Result.Failure<Policy>(parsed.Error!);
        }

        PolicyDocument document = parsed.Value;
        if (!Version.TryParse(document.SchemaVersion, out Version? version) || version.Major != SupportedMajorVersion)
        {
            return Refuse(DocumentErrors.SchemaVersionUnsupported,
                $"The document is version {document.SchemaVersion}; this application reads {SupportedMajorVersion}.x.");
        }

        LineDefinition? line = _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, document.Policy.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == document.Policy.CatalogVersion);
        if (line is null)
        {
            return Refuse(DocumentErrors.CatalogUnknown,
                $"No catalog version {document.Policy.CatalogVersion} of {document.Policy.LobCode} is registered.");
        }

        Result<Policy> restored = PolicyDocumentReader.Read(document, line);
        if (restored.IsFailure)
        {
            return restored;
        }

        Policy policy = restored.Value;
        PolicyValidationReport report = PolicyValidator.Validate(policy, line, policy.Status);
        if (!report.IsValid)
        {
            return Refuse(DocumentErrors.Invalid,
                $"The document breaks a rule of the policy: {report.Issues[0]}.");
        }

        Result<RatingRequest> requestResult = DraftRatingRequest.Create(policy, line);
        if (requestResult.IsFailure)
        {
            return Refuse(DocumentErrors.Invalid,
                $"The document cannot be priced: {requestResult.Error}");
        }

        Result<PremiumSnapshot> snapshotResult = _rating.Rate(line, requestResult.Value);
        if (snapshotResult.IsFailure)
        {
            return Refuse(DocumentErrors.Invalid,
                $"The document cannot be priced: {snapshotResult.Error}");
        }

        return Matches(document.Premium, snapshotResult.Value)
            ? Result.Success(policy)
            : Refuse(DocumentErrors.PremiumMismatch,
                $"The premium of the document is not the premium of its selections: {document.Premium.Total} against {snapshotResult.Value.Total}.");
    }

    /// <summary>Whether the premium block of the document is the snapshot the selections rate.</summary>
    /// <remarks>
    /// Every row, every adjustment and the total are compared, not only the total: a file whose rows were
    /// edited and whose total still adds up is not the premium the engine produced, and the document is the
    /// record of what the engine produced (docs/policy-document.md §6, step 6).
    /// </remarks>
    private static bool Matches(PolicyDocumentPremium document, PremiumSnapshot snapshot)
    {
        if (document.EngineVersion != snapshot.EngineVersion
            || document.Rows.Count != snapshot.Rows.Count
            || document.Adjustments.Count != snapshot.Adjustments.Count)
        {
            return false;
        }

        for (int index = 0; index < document.Rows.Count; index++)
        {
            PolicyDocumentPremiumRow recorded = document.Rows[index];
            PremiumRow rated = snapshot.Rows[index];

            if (!string.Equals(recorded.CoverageCode, rated.CoverageCode, StringComparison.Ordinal)
                || recorded.ObjectId != rated.ObjectId
                || !Near(recorded.Premium, rated.Premium)
                || !Near(recorded.Base, rated.Base)
                || !Near(recorded.ExposureUnits, rated.ExposureUnits)
                || !Near(recorded.RateValue, rated.RateValue)
                || !Near(recorded.LimitMultiplier, rated.LimitMultiplier)
                || !Near(recorded.DeductibleMultiplier, rated.DeductibleMultiplier)
                || recorded.FactorsApplied.Count != rated.FactorsApplied.Count)
            {
                return false;
            }

            for (int factor = 0; factor < recorded.FactorsApplied.Count; factor++)
            {
                PolicyDocumentAppliedFactor written = recorded.FactorsApplied[factor];
                AppliedFactor actual = rated.FactorsApplied[factor];

                if (!string.Equals(written.Code, actual.Code, StringComparison.Ordinal)
                    || !string.Equals(written.BandKey, actual.BandKey, StringComparison.Ordinal)
                    || !Near(written.Multiplier, actual.Multiplier))
                {
                    return false;
                }
            }
        }

        for (int index = 0; index < document.Adjustments.Count; index++)
        {
            PolicyDocumentAdjustment recorded = document.Adjustments[index];
            Adjustment rated = snapshot.Adjustments[index];

            if (!string.Equals(recorded.Code, rated.Code, StringComparison.Ordinal)
                || !Near(recorded.Amount, rated.Amount))
            {
                return false;
            }
        }

        return Near(document.Net, snapshot.Net)
            && Near(document.Fees, snapshot.Fees)
            && Near(document.TaxRate, snapshot.TaxRate)
            && Near(document.Tax, snapshot.Tax)
            && Near(document.Total, snapshot.Total)
            && document.MinimumPremiumApplied == snapshot.MinimumPremiumApplied;
    }

    /// <summary>Whether two amounts are the same amount within the tolerance of a re-rating.</summary>
    private static bool Near(decimal recorded, decimal rated) => Math.Abs(recorded - rated) <= PremiumTolerance;

    /// <summary>A refusal of the import.</summary>
    private static Result<Policy> Refuse(string code, string message) =>
        Result.Failure<Policy>(Error.Of(code, message));
}
