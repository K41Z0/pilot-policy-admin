namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// The zone of a destination country, as the travel line bands it (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// <para>
/// The line asks which countries the trip visits and prices a zone; the zone of a country is not in the
/// catalog, because a tariff names the band it sells rather than the world map. The table below is that
/// map: the pilot's zones, in the order the catalog publishes them, where a higher number is the higher
/// risk. The list is deliberately short — the countries a Latvian travel policy is sold for — and a country
/// it does not name falls in the last open zone rather than failing the quote: an unlisted destination is
/// priced as the rest of the world, which is what the band means.
/// </para>
/// <para>
/// The zone of a trip of several countries is the highest zone it names, because the whole trip is exposed
/// to the riskiest destination it visits.
/// </para>
/// </remarks>
public static class DestinationZones
{
    private const int EuropeanUnion = 1;
    private const int Europe = 2;
    private const int NorthAmericaJapanAustralia = 3;
    private const int World = 4;
    private const int HighRisk = 5;

    private static readonly string[] BandKeys = ["Z1_EU", "Z2_EUROPE", "Z3_NA_JP_AU", "Z4_WORLD", "Z5_HIGH_RISK"];

    private static readonly Dictionary<string, int> Zones = new(StringComparer.OrdinalIgnoreCase)
    {
        // The European Union and the European Economic Area.
        ["AT"] = EuropeanUnion,
        ["BE"] = EuropeanUnion,
        ["BG"] = EuropeanUnion,
        ["HR"] = EuropeanUnion,
        ["CY"] = EuropeanUnion,
        ["CZ"] = EuropeanUnion,
        ["DK"] = EuropeanUnion,
        ["EE"] = EuropeanUnion,
        ["FI"] = EuropeanUnion,
        ["FR"] = EuropeanUnion,
        ["DE"] = EuropeanUnion,
        ["GR"] = EuropeanUnion,
        ["HU"] = EuropeanUnion,
        ["IE"] = EuropeanUnion,
        ["IT"] = EuropeanUnion,
        ["LV"] = EuropeanUnion,
        ["LT"] = EuropeanUnion,
        ["LU"] = EuropeanUnion,
        ["MT"] = EuropeanUnion,
        ["NL"] = EuropeanUnion,
        ["PL"] = EuropeanUnion,
        ["PT"] = EuropeanUnion,
        ["RO"] = EuropeanUnion,
        ["SK"] = EuropeanUnion,
        ["SI"] = EuropeanUnion,
        ["ES"] = EuropeanUnion,
        ["SE"] = EuropeanUnion,
        ["IS"] = EuropeanUnion,
        ["LI"] = EuropeanUnion,
        ["NO"] = EuropeanUnion,

        // Europe outside the European Union and the European Economic Area.
        ["GB"] = Europe,
        ["CH"] = Europe,
        ["RS"] = Europe,
        ["BA"] = Europe,
        ["MK"] = Europe,
        ["AL"] = Europe,
        ["ME"] = Europe,
        ["TR"] = Europe,
        ["MD"] = Europe,
        ["XK"] = Europe,

        // The United States, Canada, Japan and Australia.
        ["US"] = NorthAmericaJapanAustralia,
        ["CA"] = NorthAmericaJapanAustralia,
        ["JP"] = NorthAmericaJapanAustralia,
        ["AU"] = NorthAmericaJapanAustralia,
        ["NZ"] = NorthAmericaJapanAustralia,

        // Countries of elevated risk, as the line's fifth band publishes them.
        ["RU"] = HighRisk,
        ["BY"] = HighRisk,
        ["UA"] = HighRisk,
        ["SY"] = HighRisk,
        ["IQ"] = HighRisk,
        ["AF"] = HighRisk,
        ["IR"] = HighRisk,
        ["KP"] = HighRisk,
        ["LY"] = HighRisk,
        ["YE"] = HighRisk,
        ["SO"] = HighRisk,
        ["SS"] = HighRisk,
        ["VE"] = HighRisk,
        ["HT"] = HighRisk,
    };

    /// <summary>The zone of one country, as the number of the catalog band.</summary>
    /// <param name="countryCode">An ISO 3166-1 alpha-2 code.</param>
    /// <returns>The zone, <see cref="World"/> for a country the table does not name.</returns>
    public static int Of(string countryCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(countryCode);

        return Zones.TryGetValue(countryCode, out int zone) ? zone : World;
    }

    /// <summary>The key of the catalog band of the highest zone the countries name.</summary>
    /// <param name="countryCodes">The destination countries.</param>
    /// <returns>The band key, for example <c>Z2_EUROPE</c>.</returns>
    /// <exception cref="ArgumentException">The list carries no country.</exception>
    public static string Highest(IReadOnlyList<string> countryCodes)
    {
        ArgumentNullException.ThrowIfNull(countryCodes);
        if (countryCodes.Count == 0)
        {
            throw new ArgumentException("A trip names at least one destination country.", nameof(countryCodes));
        }

        int highest = countryCodes.Max(Of);
        return BandKeys[Math.Clamp(highest, 1, BandKeys.Length) - 1];
    }
}
