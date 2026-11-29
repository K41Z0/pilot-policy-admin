using Microsoft.Extensions.Localization;
using MudBlazor;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// Translates the system strings of MudBlazor — the buttons of the stepper, for example — into the language
/// of the interface (ARCHITECTURE.md §4.13).
/// </summary>
/// <remarks>
/// <para>
/// MudBlazor asks its <see cref="MudLocalizer"/> for a key of its own vocabulary and falls back to English
/// when the key is not found, so the application has to answer with its own resources or the words of the
/// component library stay English in a Russian screen.
/// </para>
/// <para>
/// The keys are mapped onto the resource keys of <c>Ui.resx</c> instead of being hard-coded here: the two
/// languages then live in one place, and a key that is added to the mapping without a translation fails the
/// same way every other missing key does.
/// </para>
/// </remarks>
public sealed class MudUiLocalizer : MudLocalizer
{
    private static readonly Dictionary<string, string> Keys =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["MudStepper_Complete"] = "mud.stepper.complete",
            ["MudStepper_Next"] = "mud.stepper.next",
            ["MudStepper_Previous"] = "mud.stepper.previous",
            ["MudStepper_Reset"] = "mud.stepper.reset",
            ["MudStepper_Skip"] = "mud.stepper.skip",
        };

    private readonly UiText _text;

    /// <summary>Creates the localizer over the resources of the application.</summary>
    /// <param name="text">The reader of the resources.</param>
    /// <exception cref="ArgumentNullException">The reader is null.</exception>
    public MudUiLocalizer(UiText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
    }

    /// <inheritdoc />
    public override LocalizedString this[string key] =>
        Keys.TryGetValue(key, out string? resource)
            ? new LocalizedString(key, _text[resource], resourceNotFound: false)
            : new LocalizedString(key, key, resourceNotFound: true);

    /// <inheritdoc />
    public override LocalizedString this[string key, params object[] arguments] =>
        Keys.TryGetValue(key, out string? resource)
            ? new LocalizedString(key, _text.Format(resource, arguments), resourceNotFound: false)
            : new LocalizedString(key, key, resourceNotFound: true);
}
