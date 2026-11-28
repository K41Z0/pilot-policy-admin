using Bunit;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The coverage step: a card per coverage, its limits and its deductible, and the premium of the row the
/// engine priced (ARCHITECTURE.md §4.12).
/// </summary>
[TestClass]
public sealed class CoverageStepTests : UiTestContext
{
    [TestMethod]
    public void TheCard_OfASelectedCoverage_ShowsTheRowTheEnginePriced()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        IRenderedComponent<TestHost> cut = RenderInHost<CoverageStep>();

        string premium = Resolve<UiText>().Money(session.RowOf("AUTO_COMP")!.Premium, session.Currency);
        Assert.Contains(premium, cut.Find("[data-testid=coverage-AUTO_COMP]").TextContent);
    }

    [TestMethod]
    public void TheCard_TakesACoverageOutOfTheDraft_WhenTheReaderUnticksIt()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        IRenderedComponent<TestHost> cut = RenderInHost<CoverageStep>();
        decimal before = session.Premium!.Total;

        cut.Find("[data-testid=coverage-AUTO_TOWING] input[type=checkbox]").Change(false);

        Assert.IsFalse(session.Draft!.ActiveCoverages.Any(coverage => coverage.Code == "AUTO_TOWING"));
        Assert.IsLessThan(before, session.Premium!.Total);
    }

    [TestMethod]
    public void TheCard_OffersTheLimitAndTheDeductibleOfTheCoverage()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_PROPERTY");

        IRenderedComponent<TestHost> cut = RenderInHost<CoverageStep>();

        Assert.HasCount(1, cut.FindAll("[data-testid=limit-PROP_B]"), "The card offers the limit sets of the coverage.");
        Assert.HasCount(1, cut.FindAll("[data-testid=deductible-PROP_B]"), "The card offers the deductibles of the coverage.");
    }
}
