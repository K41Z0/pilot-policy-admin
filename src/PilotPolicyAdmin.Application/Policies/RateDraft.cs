using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// The premium of the draft: the request that describes its selections, priced by the rating service
/// (ARCHITECTURE.md §4.9, docs/rating-model-v1.md §3).
/// </summary>
/// <remarks>
/// The number the side panel shows and the number the document records are this one snapshot: the draft
/// stores no premium, so a stale total cannot exist. A draft whose questions are not all answered cannot be
/// turned into a request — the engine prices values, not gaps — and the failure names the source it is
/// missing, which the wizard shows as the reason the premium is not available yet.
/// </remarks>
public sealed class RateDraft
{
    private readonly ILineCatalog _catalog;
    private readonly IRatingService _rating;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the line is read from.</param>
    /// <param name="rating">The service that prices a request.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public RateDraft(ILineCatalog catalog, IRatingService rating)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rating);

        _catalog = catalog;
        _rating = rating;
    }

    /// <summary>Prices the current selections of the draft.</summary>
    /// <param name="draft">The draft.</param>
    /// <returns>The snapshot, or the first reason the draft cannot be priced.</returns>
    public Result<PremiumSnapshot> Execute(Policy draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        Result<LineDefinition> lineResult = DraftLine.Find(_catalog, draft);
        if (lineResult.IsFailure)
        {
            return Result.Failure<PremiumSnapshot>(lineResult.Error!);
        }

        LineDefinition line = lineResult.Value;
        Result<RatingRequest> requestResult = DraftRatingRequest.Create(draft, line);
        return requestResult.IsFailure
            ? Result.Failure<PremiumSnapshot>(requestResult.Error!)
            : _rating.Rate(line, requestResult.Value);
    }
}
