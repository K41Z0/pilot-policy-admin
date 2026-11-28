namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>How a factor reads the value of its source (docs/rating-model-v1.md §4).</summary>
public enum FactorKind
{
    /// <summary>The source is a named value such as an option; each band names one of them.</summary>
    Choice = 0,

    /// <summary>The source is a number; each band is a half-open range <c>[Min, Max)</c>.</summary>
    Range = 1,
}

/// <summary>
/// One band of a factor with its multiplier (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// The range of a band is half-open, <c>[Min, Max)</c>, so every numeric source lands in exactly one band
/// of its factor. A band of an enumeration names the option in <paramref name="Key"/> and leaves the
/// bounds empty.
/// </remarks>
/// <param name="Key">The key of the band, as the catalog and the snapshot record it.</param>
/// <param name="Label">The label of the band in the language of the catalog.</param>
/// <param name="Min">The inclusive lower bound of a range band.</param>
/// <param name="Max">The exclusive upper bound of a range band.</param>
/// <param name="Multiplier">The multiplier of the band, greater than zero.</param>
public sealed record FactorBand(string Key, string Label, decimal? Min, decimal? Max, decimal Multiplier);

/// <summary>
/// A rating factor: a situation of the risk, the coverages it prices, and one multiplier per band
/// (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// <paramref name="AppliesTo"/> names the coverages the factor prices; the single entry <c>*</c> means
/// every coverage of the line and never no coverage. A factor applies only where it is declared, which is
/// what keeps irrelevant data out of the arithmetic: the driver's age does not price towing and rental.
/// </remarks>
public sealed record FactorDefinition
{
    /// <summary>The code of the factor, unique inside the line.</summary>
    public required string Code { get; init; }

    /// <summary>The name of the factor in the language of the catalog.</summary>
    public required string Label { get; init; }

    /// <summary>How the factor reads its source.</summary>
    public required FactorKind Kind { get; init; }

    /// <summary>
    /// The source of the value, as the catalog names it: an answer code such as <c>Q_AUTO_GARAGING</c>, a
    /// detail of an object such as <c>vehicle.costNew</c>, or a count such as
    /// <c>policy.objects(VEHICLE).count</c>.
    /// </summary>
    public required string Source { get; init; }

    /// <summary>The coverages the factor prices, or the single entry <c>*</c>.</summary>
    public IReadOnlyList<string> AppliesTo { get; init; } = [];

    /// <summary>The bands of the factor, in catalog order.</summary>
    public IReadOnlyList<FactorBand> Bands { get; init; } = [];

    /// <summary>Whether the factor prices the given coverage.</summary>
    public bool Prices(string coverageCode) =>
        AppliesTo.Contains("*", StringComparer.Ordinal) || AppliesTo.Contains(coverageCode, StringComparer.Ordinal);
}
