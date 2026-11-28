using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Abstractions;

/// <summary>
/// The price of a rating request against a catalog version (ARCHITECTURE.md §4.9).
/// </summary>
/// <remarks>
/// The port exists because the premium of a real product is computed where the tariff and the policy are,
/// which is a server, while the pilot computes it in the browser. What the port receives is a
/// <see cref="RatingRequest"/> that the application built from the draft — the engine never reads the
/// draft, so the request is the whole contract, and a backend adapter would send the same value.
/// </remarks>
public interface IRatingService
{
    /// <summary>Prices the request against the line.</summary>
    /// <param name="line">The catalog version the request is priced with.</param>
    /// <param name="request">The selections and the objects the exposure is counted from.</param>
    /// <returns>The snapshot, or the first reason the request cannot be priced.</returns>
    Result<PremiumSnapshot> Rate(LineDefinition line, RatingRequest request);
}
