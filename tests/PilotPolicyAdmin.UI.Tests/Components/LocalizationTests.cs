using Bunit;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Pages;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The language of a screen that is already open: switching it changes the words of the steps and of the
/// component library, not only of the page (ARCHITECTURE.md §4.13).
/// </summary>
/// <remarks>
/// A step that renders text is a component of its own; it hears the change of language only if it subscribed
/// when it started. These tests render a step beside the switch and change the language on it, which is what
/// the reader does — and what a page-level test cannot see.
/// </remarks>
[TestClass]
public sealed class LocalizationTests : UiTestContext
{
    [TestMethod]
    public void TheFieldLabels_OfARenderedStep_SwitchWithTheLanguage()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<LanguageSwitch>(0);
            builder.CloseComponent();
            builder.OpenComponent<PartyStep>(1);
            builder.CloseComponent();
        }));

        Assert.Contains("Full name", cut.Markup, "The step is rendered in English.");

        cut.Find("[data-testid=language-ru]").Click();

        cut.WaitForAssertion(() => Assert.Contains("ФИО", cut.Markup, "The label of the field follows the language."));
        Assert.DoesNotContain("Full name", cut.Markup, "No label of the rendered step stays English.");

        cut.Find("[data-testid=language-en]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Full name", cut.Markup, "The label follows the language back."));
        Assert.DoesNotContain("ФИО", cut.Markup, "No label of the rendered step stays Russian.");
    }

    [TestMethod]
    public void TheStepperButtons_OfAnOpenWizard_SwitchWithTheLanguage()
    {
        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<LanguageSwitch>(0);
            builder.CloseComponent();
            builder.OpenComponent<Wizard>(1);
            builder.AddAttribute(2, nameof(Wizard.LobCode), "LOB_AUTO");
            builder.CloseComponent();
        }));

        Assert.AreEqual("Previous", cut.Find(".mud-stepper-button-previous").TextContent.Trim());
        Assert.AreEqual("Next", cut.Find(".mud-stepper-button-next").TextContent.Trim());

        cut.Find("[data-testid=language-ru]").Click();

        cut.WaitForAssertion(() =>
            Assert.AreEqual("Назад", cut.Find(".mud-stepper-button-previous").TextContent.Trim(), "The stepper speaks Russian."));
        Assert.AreEqual("Далее", cut.Find(".mud-stepper-button-next").TextContent.Trim());

        cut.Find("[data-testid=language-en]").Click();

        cut.WaitForAssertion(() =>
            Assert.AreEqual("Previous", cut.Find(".mud-stepper-button-previous").TextContent.Trim(), "The stepper speaks English again."));
    }
}
