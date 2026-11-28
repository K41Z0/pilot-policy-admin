using System.Globalization;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The language of the user interface, and the event a component listens to when it changes
/// (ARCHITECTURE.md §4.13).
/// </summary>
/// <remarks>
/// The culture of the reader is application state, not a property of a component: a switch in the header
/// changes it once, every component that renders text asks this service for the current culture, and an
/// event tells them to render again. Two languages are supported — English and Russian — and a name that is
/// neither falls back to English rather than leaving the screen in an undefined language.
/// </remarks>
public sealed class LocalizationService
{
    /// <summary>The culture the interface starts in.</summary>
    public static readonly CultureInfo DefaultCulture = CultureInfo.GetCultureInfo("en");

    /// <summary>The culture of the Russian interface.</summary>
    public static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru");

    /// <summary>The languages the interface is written in.</summary>
    public static readonly IReadOnlyList<CultureInfo> SupportedCultures = [DefaultCulture, RussianCulture];

    /// <summary>Creates the service in the default language.</summary>
    public LocalizationService() => Apply(DefaultCulture);

    /// <summary>The language the interface is rendered in.</summary>
    public CultureInfo Culture { get; private set; } = DefaultCulture;

    /// <summary>Raised after the language changed; a component re-renders on it.</summary>
    public event Action? CultureChanged;

    /// <summary>Switches the interface to a language, or to English when the name is not supported.</summary>
    /// <param name="name">A culture name, for example <c>en</c> or <c>ru</c>.</param>
    public void SetCulture(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        CultureInfo culture = SupportedCultures.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? DefaultCulture;

        if (string.Equals(culture.Name, Culture.Name, StringComparison.Ordinal))
        {
            return;
        }

        Apply(culture);
        CultureChanged?.Invoke();
    }

    /// <summary>Makes the language the one the resource manager and the number formats read.</summary>
    private void Apply(CultureInfo culture)
    {
        Culture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
