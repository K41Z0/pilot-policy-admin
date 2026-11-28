using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Rating;

/// <summary>
/// One factor of the line as the premium row applied it: which band the risk fell in and the multiplier
/// that band carries (docs/rating-model-v1.md §5).
/// </summary>
/// <param name="Code">The code of the factor, as the catalog declares it.</param>
/// <param name="BandKey">The key of the band the risk fell in.</param>
/// <param name="Multiplier">The multiplier of the band.</param>
public sealed record AppliedFactor(string Code, string BandKey, decimal Multiplier);

/// <summary>
/// The premium of one selected coverage, with everything a reader needs to recompute it without the
/// catalog (docs/rating-model-v1.md §5).
/// </summary>
/// <remarks>
/// The row is the unit of the document: a reader recomputes <see cref="Base"/> from
/// <see cref="RateType"/>, <see cref="RateValue"/> and <see cref="ExposureUnits"/>, and
/// <see cref="Premium"/> from the base, the multipliers of <see cref="FactorsApplied"/> and the two
/// loadings. Nothing is rounded until the premium, so the row adds up to the cents it shows.
/// </remarks>
/// <param name="CoverageCode">The code of the coverage.</param>
/// <param name="ObjectId">The insured object the coverage applies to, for a coverage of object scope.</param>
/// <param name="RateType">How the published rate is applied to the exposure.</param>
/// <param name="RateValue">The rate as published: money for a flat rate, per mille for a per-mille rate, a fraction for a percentage rate.</param>
/// <param name="ExposureUnits">The units the base was computed from: vehicles, locations, travellers, trips, or 1.</param>
/// <param name="Base">The rate applied to the exposure, before the factors and the loadings.</param>
/// <param name="FactorsApplied">The factors that price this coverage, in the order the catalog declares them.</param>
/// <param name="LimitMultiplier">The multiplier of the chosen limit set.</param>
/// <param name="DeductibleMultiplier">The multiplier of the chosen deductible; 1 where the coverage offers none.</param>
/// <param name="Premium">The rounded premium: the base times the factors and the two multipliers, rounded once.</param>
public sealed record PremiumRow(
    string CoverageCode,
    Guid? ObjectId,
    RateType RateType,
    decimal RateValue,
    decimal ExposureUnits,
    decimal Base,
    IReadOnlyList<AppliedFactor> FactorsApplied,
    decimal LimitMultiplier,
    decimal DeductibleMultiplier,
    decimal Premium);
