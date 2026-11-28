using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Stores the document of the draft, so the draft survives a reload of the page (docs/policy-document.md
/// §5, §6.7).
/// </summary>
/// <remarks>
/// <para>
/// The store keeps documents, not entities, so a draft is persisted only when it has one: a draft that
/// breaks a rule of its own status, or that the engine cannot price, is not yet a policy and is not
/// written. The last document that was written stays the current one, which is what a reload returns —
/// the document of the last complete step, never a half-filled form that no reader could interpret.
/// </para>
/// <para>
/// The premium of the document is the snapshot of this moment, computed by the same engine the side panel
/// uses, so the stored file and the downloaded file are the same bytes for the same draft.
/// </para>
/// </remarks>
public sealed class SavePolicyDraft
{
    private readonly ILineCatalog _catalog;
    private readonly IRatingService _rating;
    private readonly IPolicyDraftStore _store;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the line is read from.</param>
    /// <param name="rating">The service that prices the draft.</param>
    /// <param name="store">The store of the documents.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public SavePolicyDraft(ILineCatalog catalog, IRatingService rating, IPolicyDraftStore store)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rating);
        ArgumentNullException.ThrowIfNull(store);

        _catalog = catalog;
        _rating = rating;
        _store = store;
    }

    /// <summary>Stores the document of the draft when it has one.</summary>
    /// <param name="draft">The draft.</param>
    /// <returns>Success, or the reason the store could not be written.</returns>
    /// <exception cref="ArgumentNullException">The draft is null.</exception>
    public Result Execute(Policy draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        Result<LineDefinition> lineResult = DraftLine.Find(_catalog, draft);
        if (lineResult.IsFailure)
        {
            return Result.Failure(lineResult.Error!);
        }

        LineDefinition line = lineResult.Value;
        PolicyValidationReport report = PolicyValidator.Validate(draft, line, draft.Status);
        if (!report.IsValid)
        {
            return Result.Success();
        }

        Result<RatingRequest> requestResult = DraftRatingRequest.Create(draft, line);
        if (requestResult.IsFailure)
        {
            return Result.Success();
        }

        Result<PremiumSnapshot> snapshotResult = _rating.Rate(line, requestResult.Value);
        if (snapshotResult.IsFailure)
        {
            return Result.Success();
        }

        PolicyDocument document = PolicyDocumentBuilder.Build(draft, line, snapshotResult.Value, report);
        return _store.Save(draft.PolicyId, PolicyDocumentJson.Serialize(document));
    }
}
