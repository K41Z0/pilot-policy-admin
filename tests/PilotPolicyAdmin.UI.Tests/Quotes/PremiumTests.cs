using Bunit;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Quotes;

/// <summary>
/// The premium of the wizard: the number the side panel shows is the engine output for the draft that is on
/// the screen (ARCHITECTURE.md §4.12, §8.2).
/// </summary>
[TestClass]
public sealed class PremiumTests : UiTestContext
{
    [TestMethod]
    [DataRow("LOB_AUTO")]
    [DataRow("LOB_PROPERTY")]
    [DataRow("LOB_TRAVEL")]
    public void TheQuote_OfEveryLine_IsPricedByTheEngine(string lobCode)
    {
        WizardSession session = Resolve<WizardSession>();

        Complete(session, lobCode);

        Assert.IsNotNull(session.Premium, $"{lobCode} is priced once every answer is given.");
        Assert.IsNull(session.Failure);
        Assert.HasCount(session.Draft!.ActiveCoverages.Count, session.Premium.Rows, "One premium row per selected coverage.");
        Assert.AreEqual(session.Premium.Net + session.Premium.Fees + session.Premium.Tax, session.Premium.Total);
    }

    [TestMethod]
    public void ThePanel_ShowsTheTotalOfTheSnapshot()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        IRenderedComponent<TestHost> cut = RenderInHost<PremiumPanel>();

        string expected = Resolve<UiText>().Money(session.Premium!.Total, session.Currency);
        Assert.AreEqual(expected, cut.Find("[data-testid=premium-total]").TextContent.Trim());
        Assert.HasCount(0, cut.FindAll("[data-testid=premium-empty]"));
        Assert.HasCount(session.Premium.Rows.Count, cut.FindAll("[data-testid^=premium-row-]"));
    }

    [TestMethod]
    public void ThePanel_ShowsTheEmptyState_BeforeTheRiskIsDescribed()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PremiumPanel>();

        Assert.HasCount(1, cut.FindAll("[data-testid=premium-empty]"));
        Assert.HasCount(0, cut.FindAll("[data-testid=premium-total]"));
    }

    [TestMethod]
    public void ThePremium_DoesNotChange_WhenTheQuoteIsBound()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        decimal quoted = session.Premium!.Total;

        Assert.IsTrue(session.Bind().IsSuccess);
        Assert.AreEqual(PolicyStatus.Bound, session.Draft!.Status);
        Assert.AreEqual(quoted, session.Premium!.Total, "Binding does not reprice the quote.");
    }

    [TestMethod]
    public void ThePremium_FollowsACoverageTheReaderTakesOut()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        PremiumSnapshot before = session.Premium!;

        Assert.IsTrue(session.SelectCoverage("AUTO_TOWING", null, null, selected: false).IsSuccess);

        Assert.HasCount(before.Rows.Count - 1, session.Premium!.Rows);
        Assert.IsLessThan(before.Total, session.Premium.Total);
    }

    [TestMethod]
    public void ThePanel_RepaintsWhenTheReaderTakesACoverageOutOnTheCards()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<CoverageStep>(0);
            builder.CloseComponent();
            builder.OpenComponent<PremiumPanel>(1);
            builder.CloseComponent();
        }));

        string quoted = cut.Find("[data-testid=premium-total]").TextContent.Trim();

        cut.Find("[data-testid=coverage-AUTO_TOWING] input[type=checkbox]").Change(false);

        cut.WaitForAssertion(() => Assert.AreNotEqual(quoted, cut.Find("[data-testid=premium-total]").TextContent.Trim(),
            "The panel is the premium of the draft on the screen, not the one it was priced at before."));
        Assert.AreEqual(
            Resolve<UiText>().Money(session.Premium!.Total, session.Currency),
            cut.Find("[data-testid=premium-total]").TextContent.Trim());
    }
}
