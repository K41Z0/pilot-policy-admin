using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Rating;

/// <summary>
/// The value of one factor's source, as the caller resolved it from the policy
/// (docs/rating-model-v1.md §3, step 5a).
/// </summary>
/// <remarks>
/// A factor reads either a key — an option of a question, a territory, a yes or a no — or a number: an
/// age, a mileage, a count, a cost. The engine never reads the policy itself, so the caller states the
/// value here: the driver's age is a number it derives from a date of birth, and the zone of a
/// destination is a key it derives from a country list. The rating model keeps that mapping out of the
/// formula on purpose: a source is a name in the catalog, and what fills it is the application's
/// knowledge, not the engine's.
/// </remarks>
public sealed record FactorValue
{
    private FactorValue(string? choice, decimal? number)
    {
        Choice = choice;
        Number = number;
    }

    /// <summary>The key of the value, for a factor of kind <see cref="FactorKind.Choice"/>.</summary>
    public string? Choice { get; }

    /// <summary>The numeric value, for a factor of kind <see cref="FactorKind.Range"/>.</summary>
    public decimal? Number { get; }

    /// <summary>A value named by a key, for example <c>RIGA</c> or <c>STANDARD</c>.</summary>
    /// <param name="key">The key, as the bands of the factor name it.</param>
    /// <exception cref="ArgumentException">The key is null, empty or white space.</exception>
    public static FactorValue FromChoice(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return new FactorValue(key, number: null);
    }

    /// <summary>A numeric value, for example an age, a mileage or a count.</summary>
    /// <param name="value">The number.</param>
    public static FactorValue FromNumber(decimal value) => new(choice: null, number: value);
}

/// <summary>
/// One coverage the policy selected, with what the engine needs to price it: the object it insures, the
/// limit set and deductible chosen, their resolved amounts, and the values of the factors that price it
/// (docs/rating-model-v1.md §3).
/// </summary>
/// <remarks>
/// <para>
/// The selection is the request's account of the draft, not the draft: the engine never looks at a
/// <see cref="Policy"/>, so the same request always prices the same way. The resolved limits are part of
/// it because a rate of per mille or of a percentage prices the insured value the policy resolved — the
/// object's sum insured, a derived percentage of another coverage, the cost of a trip — and the catalog
/// publishes <c>0</c> for such an entry rather than the money (docs/rating-model-v1.md §2).
/// </para>
/// <para>
/// <see cref="FactorValues"/> carries a value for every factor of the line that prices
/// <see cref="CoverageCode"/>, keyed by the factor's <see cref="FactorDefinition.Source"/>. A value for a
/// factor that prices no coverage here is ignored, so one map of the risk can serve every coverage of the
/// same object; a factor that prices the coverage and has no value is <see cref="RatingErrors.FactorMissing"/>.
/// </para>
/// </remarks>
public sealed record CoverageSelection
{
    private static readonly IReadOnlyDictionary<string, FactorValue> NoFactors =
        new Dictionary<string, FactorValue>(StringComparer.Ordinal);

    /// <summary>The code of the selected coverage, as the catalog version names it.</summary>
    public required string CoverageCode { get; init; }

    /// <summary>The insured object the coverage applies to, for a coverage of object scope.</summary>
    public Guid? ObjectId { get; init; }

    /// <summary>The key of the chosen limit set, for a coverage that publishes limit sets.</summary>
    public string? LimitSetKey { get; init; }

    /// <summary>The chosen deductible, where the coverage offers one.</summary>
    public Deductible? Deductible { get; init; }

    /// <summary>The resolved limits of the coverage, with the amounts the policy holds for them.</summary>
    public IReadOnlyList<Limit> Limits { get; init; } = [];

    /// <summary>The value of every factor source the line prices this coverage from.</summary>
    public IReadOnlyDictionary<string, FactorValue> FactorValues { get; init; } = NoFactors;
}

/// <summary>
/// What the rating engine prices: the line, the selected coverages with their factor values, and the
/// insured objects the exposure is counted from (docs/rating-model-v1.md §3).
/// </summary>
/// <remarks>
/// A pure input. The engine resolves the line by <see cref="LobCode"/> and <see cref="CatalogVersion"/>,
/// counts the units of exposure from <see cref="Objects"/>, prices every selection, and returns the
/// snapshot. Nothing else is read: no clock, no store, no current draft, so two identical requests
/// produce identical snapshots (ARCHITECTURE.md §4.9).
/// </remarks>
public sealed record RatingRequest
{
    /// <summary>The line of the policy, for example <c>LOB_AUTO</c>.</summary>
    public required string LobCode { get; init; }

    /// <summary>The catalog version the policy was quoted against; the tariff that prices it.</summary>
    public required int CatalogVersion { get; init; }

    /// <summary>The coverages to price, one selection per coverage and object.</summary>
    public required IReadOnlyList<CoverageSelection> Coverages { get; init; }

    /// <summary>The insured objects the selections name, for the exposure a basis counts from them.</summary>
    public IReadOnlyList<InsuredObject> Objects { get; init; } = [];
}
