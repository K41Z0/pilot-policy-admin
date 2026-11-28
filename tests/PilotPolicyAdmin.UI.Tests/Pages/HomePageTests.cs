using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using PilotPolicyAdmin.UI.Pages;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Pages;

[TestClass]
public sealed class HomePageTests : Bunit.BunitContext
{
    public HomePageTests()
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [TestMethod]
    public void Home_ShowsTheTitleFromTheResource()
    {
        IRenderedComponent<Home> cut = Render<Home>();

        Assert.Contains(UiText.HomeTitle, cut.Markup);
    }

    [TestMethod]
    public void Home_ShowsTheStatusLineFromTheResource()
    {
        IRenderedComponent<Home> cut = Render<Home>();

        Assert.Contains(UiText.HomeStatus, cut.Markup);
    }
}
