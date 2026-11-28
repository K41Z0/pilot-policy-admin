using Microsoft.AspNetCore.Components;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The base of the layout: it renders again when the language changes, like every other component that shows
/// text (ARCHITECTURE.md §4.13).
/// </summary>
/// <remarks>
/// A layout is a component with a body, so it needs <see cref="LayoutComponentBase"/> and cannot derive from
/// <see cref="LocalizedComponent"/>; the subscription is the same and is kept here rather than in the layout
/// file, which should hold markup.
/// </remarks>
public abstract class LocalizedLayout : LayoutComponentBase, IDisposable
{
    /// <summary>The reader of the resources.</summary>
    [Inject]
    protected UiText Ui { get; set; } = default!;

    /// <summary>The language of the interface.</summary>
    [Inject]
    protected LocalizationService Localization { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        Localization.CultureChanged += OnCultureChanged;
        base.OnInitialized();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the subscription to the language.</summary>
    /// <param name="disposing">Whether the call comes from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Localization.CultureChanged -= OnCultureChanged;
        }
    }

    /// <summary>Renders the layout again in the new language.</summary>
    private void OnCultureChanged() => InvokeAsync(StateHasChanged);
}
