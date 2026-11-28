using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Infrastructure.Mock.Rating;

/// <summary>
/// Prices a rating request with the domain engine over the catalog of the mock adapters
/// (docs/rating-model-v1.md §1–§3).
/// </summary>
/// <remarks>
/// The adapter holds one engine for the lines of the catalog: the engine validates the catalog when it is
/// built, so a broken tariff fails when the adapter is created rather than at the first quote
/// (ARCHITECTURE.md §5.4). Replacing the pilot with a server that prices keeps this port and changes this
/// class only.
/// </remarks>
public sealed class RatingService : IRatingService
{
    private readonly Lazy<RatingEngine> _engine;

    /// <summary>Creates the adapter over a catalog.</summary>
    /// <param name="catalog">The catalog the lines come from.</param>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    public RatingService(ILineCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        _engine = new Lazy<RatingEngine>(() =>
            RatingEngine.Create(catalog.Lines).Value);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">The line or the request is null.</exception>
    public Result<PremiumSnapshot> Rate(LineDefinition line, RatingRequest request)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(request);

        return _engine.Value.Rate(request with
        {
            LobCode = line.Code,
            CatalogVersion = line.CatalogVersion,
        });
    }
}
