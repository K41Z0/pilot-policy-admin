using Bunit;
using Microsoft.AspNetCore.Components;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.UI.Pages;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Pages;

/// <summary>
/// The home page: the lines the catalog offers, each with the way into its wizard (ARCHITECTURE.md §4.13).
/// </summary>
[TestClass]
public sealed class HomePageTests : UiTestContext
{
    [TestMethod]
    public void Home_ShowsTheTitleFromTheResource()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<Home>();

        Assert.Contains(Resolve<UiText>()["home.title"], cut.Markup);
    }

    [TestMethod]
    public void Home_OffersAQuoteOfEveryLineOfTheCatalog()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<Home>();
        NavigationManager navigation = Resolve<NavigationManager>();

        foreach (string code in Resolve<ILineCatalog>().Lines.Select(line => line.Code))
        {
            Assert.IsNotEmpty(cut.FindAll($"[data-testid=line-{code}]"), $"{code} has a card.");
            cut.Find($"[data-testid=start-{code}]").Click();
            Assert.IsTrue(navigation.Uri.EndsWith($"/wizard/{code}", StringComparison.Ordinal), navigation.Uri);
        }
    }
}
