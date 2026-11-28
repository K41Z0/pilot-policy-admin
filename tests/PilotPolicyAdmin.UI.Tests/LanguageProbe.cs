using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests;

/// <summary>
/// The language switch beside one line of text: the smallest tree in which a change of language is visible
/// (ARCHITECTURE.md §4.13).
/// </summary>
public sealed class LanguageProbe : LocalizedComponent
{
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<LanguageSwitch>(0);
        builder.CloseComponent();
        builder.OpenElement(1, "span");
        builder.AddAttribute(2, "data-testid", "probe-text");
        builder.AddContent(3, Ui["step.party"]);
        builder.CloseElement();
    }
}
