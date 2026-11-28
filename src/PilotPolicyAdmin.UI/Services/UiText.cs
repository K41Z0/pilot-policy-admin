using System.Globalization;
using System.Resources;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The keys of the user interface resources (ARCHITECTURE.md §4.13). A component asks for a property,
/// never for a literal, so adding a language is adding a <c>Ui.&lt;culture&gt;.resx</c>.
/// </summary>
public static class UiText
{
    private static readonly ResourceManager Resources =
        new("PilotPolicyAdmin.UI.Resources.Ui", typeof(UiText).Assembly);

    public static string AppTitle => Get(nameof(AppTitle));

    public static string HomeTitle => Get(nameof(HomeTitle));

    public static string HomeIntro => Get(nameof(HomeIntro));

    public static string HomeStatus => Get(nameof(HomeStatus));

    public static string NotFoundTitle => Get(nameof(NotFoundTitle));

    public static string NotFoundBody => Get(nameof(NotFoundBody));

    /// <summary>
    /// Reads a resource for the current culture. A missing key fails loudly: a silent fallback to the
    /// key name would ship a screen with a code where a sentence belongs.
    /// </summary>
    private static string Get(string key) =>
        Resources.GetString(key, CultureInfo.CurrentUICulture)
        ?? throw new InvalidOperationException($"The resource key '{key}' is missing from Resources/Ui.resx.");
}
