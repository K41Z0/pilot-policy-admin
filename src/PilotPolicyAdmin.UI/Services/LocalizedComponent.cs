using Microsoft.AspNetCore.Components;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The base of every component that renders text: it injects the reader and renders again when the language
/// changes (ARCHITECTURE.md §4.13).
/// </summary>
/// <remarks>
/// The subscription is the whole reason the base type exists. A component cannot know that another component
/// switched the language, so the service raises one event and every reader listens; a component that forgets
/// to unsubscribe leaks a handler for the life of the application, which is a browser session.
/// </remarks>
public abstract class LocalizedComponent : ComponentBase, IDisposable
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

    /// <summary>Releases the subscription to the language and to anything a derived component holds.</summary>
    /// <param name="disposing">Whether the call comes from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Localization.CultureChanged -= OnCultureChanged;
        }
    }

    /// <summary>Renders the component again in the new language.</summary>
    private void OnCultureChanged() => InvokeAsync(StateHasChanged);
}
