using Bunit;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The steps of the wizard over every line and in both languages (ARCHITECTURE.md §4.12, §4.13).
/// </summary>
/// <remarks>
/// A step renders a card per coverage and a row per question the line asks, each labelled from the resources.
/// The test therefore proves two things at once: the step shows the whole offer of the line, and every code
/// of the catalog has a wording in English and in Russian — a missing key makes the reader throw, which fails
/// the test instead of shipping a screen with a code where a sentence belongs.
/// </remarks>
[TestClass]
public sealed class StepsTests : UiTestContext
{
    [TestMethod]
    [DataRow("LOB_AUTO")]
    [DataRow("LOB_PROPERTY")]
    [DataRow("LOB_TRAVEL")]
    public void TheSteps_OfEveryLine_RenderEveryCardAndQuestion_InBothLanguages(string lobCode)
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, lobCode);

        LineDefinition line = session.Line!;
        int asked = QuestionVisibility.Asked(session.Draft!, line).Count;

        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<CoverageStep>(0);
            builder.CloseComponent();
            builder.OpenComponent<QuestionStep>(1);
            builder.CloseComponent();
        }));

        Assert.HasCount(line.Coverages.Count, cut.FindAll("[data-testid^=coverage-]"), $"{lobCode} shows a card per coverage.");
        Assert.HasCount(asked, cut.FindAll("[data-testid^=question-]"), $"{lobCode} shows a row per question it asks.");

        string english = Card(cut, line.Coverages[0].Code);

        Resolve<LocalizationService>().SetCulture("ru");

        cut.WaitForAssertion(() => Assert.AreNotEqual(english, Card(cut, line.Coverages[0].Code), "The card is worded in Russian."));
        Assert.HasCount(line.Coverages.Count, cut.FindAll("[data-testid^=coverage-]"), $"{lobCode} keeps its cards in Russian.");
        Assert.HasCount(asked, cut.FindAll("[data-testid^=question-]"), $"{lobCode} keeps its questions in Russian.");
    }

    [TestMethod]
    public void TheThemeToggle_SwitchesTheInterfaceBetweenLightAndDark()
    {
        ThemeService theme = Resolve<ThemeService>();
        IRenderedComponent<TestHost> cut = RenderInHost<ThemeToggle>();

        Assert.IsFalse(theme.IsDark);
        string lightLabel = cut.Find("[data-testid=theme-toggle]").GetAttribute("aria-label")!;

        cut.Find("[data-testid=theme-toggle]").Click();

        Assert.IsTrue(theme.IsDark);
        Assert.AreNotEqual(lightLabel, cut.Find("[data-testid=theme-toggle]").GetAttribute("aria-label"),
            "The toggle says what the next press does.");

        cut.Find("[data-testid=theme-toggle]").Click();

        Assert.IsFalse(theme.IsDark);
    }

    /// <summary>The text of the card of a coverage, title and premium included.</summary>
    private static string Card(IRenderedComponent<TestHost> coverage, string coverageCode) =>
        coverage.Find($"[data-testid=coverage-{coverageCode}]").TextContent.Trim();
}
