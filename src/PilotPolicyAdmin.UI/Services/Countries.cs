namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The country codes the wizard offers where a fact is a country: a destination of a trip, a country of
/// residence, a country of a driving licence (docs/policy-document.md §2).
/// </summary>
/// <remarks>
/// A list of the countries a Latvian policy of the pilot is sold for, not the world: the interface offers
/// what a reader can pick, and the document carries the ISO 3166-1 alpha-2 code either way. The picker shows
/// the code because a country's name is data of the catalogue and not a string of a component.
/// </remarks>
public static class Countries
{
    /// <summary>The country codes the picker offers, in alphabetical order.</summary>
    public static readonly IReadOnlyList<string> Codes =
    [
        "AE", "AL", "AM", "AT", "AU", "AZ", "BA", "BE", "BG", "BR", "BY", "CA", "CH", "CN", "CY", "CZ", "DE",
        "DK", "EE", "EG", "ES", "FI", "FR", "GB", "GE", "GR", "HR", "HU", "IE", "IL", "IN", "IS", "IT", "JP",
        "LI", "LT", "LU", "LV", "MD", "ME", "MK", "MT", "MX", "NL", "NO", "NZ", "PL", "PT", "RO", "RS", "RU",
        "SE", "SI", "SK", "TH", "TR", "UA", "US", "XK", "ZA",
    ];
}
