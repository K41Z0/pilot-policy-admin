using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using MudBlazor;

namespace PilotPolicyAdmin.UI.Tests;

/// <summary>
/// The render tree a component of the application expects around it: the theme, the popover host and the
/// dialog host of MudBlazor, and the component under test.
/// </summary>
/// <remarks>
/// A page renders inside the layout in the running application, so it may use a popover (a select) or a
/// dialog without asking where they come from. A test renders the page alone, and without this host a select
/// would fail looking for a provider that the test never placed. The host is the smallest tree that makes a
/// component testable without its layout.
/// </remarks>
public sealed class TestHost : ComponentBase
{
    /// <summary>The component under test.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<MudThemeProvider>(0);
        builder.CloseComponent();
        builder.OpenComponent<MudPopoverProvider>(1);
        builder.CloseComponent();
        builder.OpenComponent<MudDialogProvider>(2);
        builder.CloseComponent();
        builder.AddContent(3, ChildContent);
    }
}
