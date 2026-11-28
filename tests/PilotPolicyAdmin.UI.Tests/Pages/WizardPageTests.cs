using Bunit;
using PilotPolicyAdmin.UI.Pages;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Pages;

/// <summary>
/// The wizard page: a quote of the line of the route, its steps, its progress, and the language it is read in
/// (ARCHITECTURE.md §4.13, §4.14).
/// </summary>
[TestClass]
public sealed class WizardPageTests : UiTestContext
{
    [TestMethod]
    public void TheWizard_ShowsTheLineOfTheRoute_AndItsSteps()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<Wizard>(("LobCode", "LOB_AUTO"));
        UiText text = Resolve<UiText>();

        Assert.AreEqual(text.Line("LOB_AUTO"), cut.Find("[data-testid=wizard-title]").TextContent.Trim());
        Assert.Contains(text.Format("wizard.quoteNumber", Resolve<WizardSession>().Draft!.QuoteNumber), cut.Markup);
        Assert.Contains(text["step.party"], cut.Markup);
        Assert.Contains(text["step.object"], cut.Markup);
        Assert.Contains(text["step.coverages"], cut.Markup);
        Assert.Contains(text["step.questions"], cut.Markup);
        Assert.Contains(text["step.review"], cut.Markup);
        Assert.Contains(text.Format("wizard.progress", 1, 5), cut.Markup);
    }

    [TestMethod]
    public void TheWizard_ShowsTheFindings_OfAnEmptyDraft()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<Wizard>(("LobCode", "LOB_TRAVEL"));

        Assert.IsNotEmpty(cut.FindAll("[data-testid^=issue-]"), "A draft with nothing in it has findings.");
        Assert.HasCount(0, cut.FindAll("[data-testid=premium-total]"));
    }

    [TestMethod]
    public void TheWizard_WalksTheStepsWithItsNavigation()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<Wizard>(("LobCode", "LOB_AUTO"));
        UiText text = Resolve<UiText>();

        Assert.AreEqual(text.Format("wizard.progress", 1, 5), cut.Find("[data-testid=wizard-progress]").TextContent.Trim());
        Assert.HasCount(1, cut.FindAll("[data-testid=party-full-name]"));

        cut.Find(".mud-stepper-button-next").Click();

        cut.WaitForAssertion(() => Assert.HasCount(0, cut.FindAll("[data-testid=party-full-name]")));
        Assert.HasCount(1, cut.FindAll("[data-testid=vehicle-vin]"));
        Assert.AreEqual(text.Format("wizard.progress", 2, 5), cut.Find("[data-testid=wizard-progress]").TextContent.Trim());

        cut.Find(".mud-stepper-button-previous").Click();

        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=party-full-name]")));
        Assert.AreEqual(text.Format("wizard.progress", 1, 5), cut.Find("[data-testid=wizard-progress]").TextContent.Trim());
    }

    [TestMethod]
    public void TheWizard_ReportsACorruptStoredDraft_InsteadOfReplacingIt()
    {
        Guid policyId = Guid.NewGuid();
        Store.Put(policyId, "this is not a policy document");

        IRenderedComponent<TestHost> cut = RenderInHost<Wizard>(("LobCode", "LOB_AUTO"));

        Assert.HasCount(1, cut.FindAll("[data-testid=wizard-failure]"), "The reason the stored draft cannot be read is shown.");
        Assert.IsNull(Resolve<WizardSession>().Draft, "No quote is started over the document the reader lost.");
        Assert.AreEqual<Guid?>(policyId, Store.ReadCurrentPolicyId().Value, "The stored document is left where it is.");
        Assert.AreEqual("this is not a policy document", Store.CurrentDocument, "The stored document is not overwritten.");
    }

    [TestMethod]
    public void TheSwitch_ChangesTheLanguageOfEveryLineOfText()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<LanguageProbe>();
        LocalizationService localization = Resolve<LocalizationService>();

        Assert.AreEqual("Insured", cut.Find("[data-testid=probe-text]").TextContent);

        cut.Find("[data-testid=language-ru]").Click();

        Assert.AreEqual("ru", localization.Culture.Name);
        Assert.AreEqual("Страхователь", cut.Find("[data-testid=probe-text]").TextContent);

        cut.Find("[data-testid=language-en]").Click();

        Assert.AreEqual("en", localization.Culture.Name);
        Assert.AreEqual("Insured", cut.Find("[data-testid=probe-text]").TextContent);
    }
}
