namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The light or dark presentation of the interface, and the event a component listens to when it changes.
/// </summary>
/// <remarks>
/// The theme is application state: two readers of one page cannot each have their own, and a component that
/// toggles it must not be the only one that knows. The choice is not persisted yet — that arrives with the
/// draft store — so a reload starts light again.
/// </remarks>
public sealed class ThemeService
{
    /// <summary>Raised after the theme changed.</summary>
    public event Action? ThemeChanged;

    /// <summary>Whether the interface is dark.</summary>
    public bool IsDark { get; private set; }

    /// <summary>Switches between the light and the dark theme.</summary>
    public void Toggle()
    {
        IsDark = !IsDark;
        ThemeChanged?.Invoke();
    }
}
