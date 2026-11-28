namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>How the published rate of a coverage is applied to the exposure (docs/rating-model-v1.md §2).</summary>
public enum RateType
{
    /// <summary>The rate is money per unit of exposure.</summary>
    Flat = 0,

    /// <summary>The rate is money per 1,000 of an amount the coverage names, for example a sum insured.</summary>
    PerMille = 1,

    /// <summary>The rate is a fraction of an amount the coverage names, for example a trip cost.</summary>
    PercentOfExposure = 2,
}

/// <summary>What one unit of exposure is for a coverage (docs/rating-model-v1.md §2).</summary>
public enum ExposureBasis
{
    /// <summary>One unit per vehicle per year.</summary>
    PerVehicleYear = 0,

    /// <summary>One unit per location per year.</summary>
    PerLocationYear = 1,

    /// <summary>One unit per insured traveller per trip.</summary>
    PerPersonTrip = 2,

    /// <summary>One unit per trip.</summary>
    PerTrip = 3,

    /// <summary>One unit per policy.</summary>
    FlatPolicy = 4,
}

/// <summary>
/// The published price of one unit of a coverage (docs/rating-model-v1.md §2).
/// </summary>
/// <remarks>
/// The engine applies <paramref name="Value"/> according to <paramref name="Type"/>: money for a flat
/// rate, money per mille of an amount for a per-mille rate, a fraction of an amount for a percentage
/// rate. A per-mille or a percentage rate must name the amount it is applied to in
/// <paramref name="ExposureField"/>.
/// </remarks>
/// <param name="Type">How the rate is applied to the exposure.</param>
/// <param name="Value">The published value.</param>
/// <param name="ExposureField">The amount the rate is applied to, for the rate types that need one.</param>
public sealed record Rate(RateType Type, decimal Value, string? ExposureField = null);
