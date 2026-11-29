using Bunit;
using Microsoft.AspNetCore.Components;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.UI.Services;
using OverviewPage = PilotPolicyAdmin.UI.Pages.Overview;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The overview of the registry: the totals of the book, its breakdowns by line and by status, and the
/// policies it took in last (docs/phase2-domain.md §5, §12).
/// </summary>
/// <remarks>
/// Every expectation here is computed from the policies the application holds — from the rows the registry
/// answers a list with and from the aggregates it answers an open with — never from the summary the page
/// reads. The page and the test therefore reach the same numbers by two different roads, and a page that
/// showed a number no policy carries fails instead of agreeing with itself.
/// </remarks>
[TestClass]
public sealed class OverviewPageTests : RegistryUiTestContext
{
    [TestMethod]
    public void TheOverview_ShowsTheKpisOfTheSeededBook()
    {
        Seed();
        IReadOnlyList<PolicyRegistryRow> rows = Rows();
        string currency = rows[0].CurrencyCode;

        IRenderedComponent<TestHost> cut = RenderInHost<OverviewPage>();
        UiText text = Resolve<UiText>();

        Assert.AreEqual(text.Count(rows.Count), Value(cut, "overview-policies-value"));
        Assert.AreEqual(
            text.Money(rows.Sum(row => row.InForcePremium), currency),
            Value(cut, "overview-premium-value"));
        Assert.AreEqual(
            text.Format("overview.refunded", text.Money(rows.Sum(row => row.RefundedPremium), currency)),
            Value(cut, "overview-refunded"));
        Assert.Contains(text.Date(Clock.Today), Value(cut, "overview-as-of"));

        // The breakdown by line: every line of the book, with the policies and the premium of that line.
        string[] lines = [.. rows.Select(row => row.LobCode).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        Assert.HasCount(lines.Length, cut.FindAll("[data-testid^=overview-line-]").Where(cell => cell.TagName == "TR"));
        foreach (string line in lines)
        {
            PolicyRegistryRow[] ofLine = [.. rows.Where(row => string.Equals(row.LobCode, line, StringComparison.Ordinal))];

            Assert.AreEqual(text.Line(line), cut.Find($"[data-testid=overview-line-{line}] td:first-child").TextContent.Trim());
            Assert.AreEqual(text.Count(ofLine.Length), Value(cut, $"overview-line-policies-{line}"));
            Assert.AreEqual(
                text.Money(ofLine.Sum(row => row.InForcePremium), currency),
                Value(cut, $"overview-line-premium-{line}"));
        }

        // The breakdown by status: every status the book holds, and nothing the book does not hold.
        PolicyStatus[] statuses = [.. rows.Select(row => row.Status).Distinct().Order()];
        Assert.HasCount(statuses.Length, cut.FindAll("[data-testid^=overview-status-]").Where(cell => cell.TagName == "TR"));
        foreach (PolicyStatus status in statuses)
        {
            Assert.AreEqual(
                text.Count(rows.Count(row => row.Status == status)),
                Value(cut, $"overview-status-count-{status}"));
        }

        // The last issued policies: the book ordered by the moment it took each one in, on one page.
        PolicyRegistryRow[] latest = [.. rows
            .OrderByDescending(row => row.IssuedAt)
            .ThenBy(row => row.PolicyNumber, StringComparer.Ordinal)
            .Take(5)];
        CollectionAssert.AreEqual(
            latest.Select(row => $"registry-row-{row.PolicyNumber}").ToArray(),
            RenderedRows(cut));
    }

    [TestMethod]
    public void TheOverview_AfterAPolicyIsIssued_CountsItAndShowsItFirst()
    {
        Seed();
        IReadOnlyList<PolicyRegistryRow> before = Rows();
        decimal premiumBefore = before.Sum(row => row.InForcePremium);
        int autoBefore = before.Count(row => string.Equals(row.LobCode, "LOB_AUTO", StringComparison.Ordinal));

        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        Assert.IsTrue(session.Report is { IsValid: true }, string.Join(" ", session.Report?.Issues ?? []));
        Assert.IsTrue(session.Bind().IsSuccess, session.Failure?.ToString());
        Result issued = Issue(session);
        Assert.IsTrue(issued.IsSuccess, issued.Error?.ToString());

        PolicyRegistryRow added = Rows().Single(row => string.Equals(
            row.PolicyNumber,
            session.Draft!.PolicyNumber,
            StringComparison.Ordinal));

        IRenderedComponent<TestHost> cut = RenderInHost<OverviewPage>();
        UiText text = Resolve<UiText>();

        Assert.AreEqual(text.Count(before.Count + 1), Value(cut, "overview-policies-value"));
        Assert.AreEqual(
            text.Money(premiumBefore + added.InForcePremium, added.CurrencyCode),
            Value(cut, "overview-premium-value"));
        Assert.AreEqual(text.Count(autoBefore + 1), Value(cut, "overview-line-policies-LOB_AUTO"));
        Assert.AreEqual("registry-row-" + added.PolicyNumber, RenderedRows(cut)[0]);
        Assert.HasCount(5, RenderedRows(cut));
    }

    [TestMethod]
    public async Task TheOverview_AfterACancellation_KeepsThePolicyAndTakesItsPremiumOutOfForce()
    {
        Seed();
        IReadOnlyList<PolicyRegistryRow> before = Rows();
        PolicyRegistryRow cancelled = before.First(row => row.Reading == PolicyReading.InForce);

        Result<OpenedPolicy> result = await Resolve<CancelPolicy>().ExecuteAsync(
            cancelled.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request.",
            "operator");
        Assert.IsTrue(result.IsSuccess, result.Error?.ToString());

        IReadOnlyList<PolicyRegistryRow> after = Rows();
        Assert.AreEqual(PolicyStatus.Cancelled, after.Single(row => row.PolicyId == cancelled.PolicyId).Status);

        IRenderedComponent<TestHost> cut = RenderInHost<OverviewPage>();
        UiText text = Resolve<UiText>();

        // The policy is still counted: a cancellation ends the cover, it does not remove the record.
        Assert.AreEqual(text.Count(before.Count), Value(cut, "overview-policies-value"));
        Assert.AreEqual(
            text.Money(before.Sum(row => row.InForcePremium) - cancelled.InForcePremium, cancelled.CurrencyCode),
            Value(cut, "overview-premium-value"));
        Assert.AreEqual(
            text.Count(before.Count(row => row.Status == PolicyStatus.Issued) - 1),
            Value(cut, "overview-status-count-Issued"));
        Assert.AreEqual(
            text.Count(before.Count(row => row.Status == PolicyStatus.Cancelled) + 1),
            Value(cut, "overview-status-count-Cancelled"));
        Assert.AreEqual(
            text.Format("overview.refunded", text.Money(after.Sum(row => row.RefundedPremium), cancelled.CurrencyCode)),
            Value(cut, "overview-refunded"));
    }

    [TestMethod]
    public void TheOverview_OfAnEmptyRegistry_SaysSo()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<OverviewPage>();
        UiText text = Resolve<UiText>();

        Assert.AreEqual(text.Count(0), Value(cut, "overview-policies-value"));
        Assert.HasCount(1, cut.FindAll("[data-testid=overview-empty]"));
        Assert.HasCount(0, RenderedRows(cut));
    }

    [TestMethod]
    public void TheOverview_NavigatesOnTheBaseUri()
    {
        Seed();
        PolicyRegistryRow latest = Rows().MaxBy(row => row.IssuedAt)!;
        NavigationManager navigation = Resolve<NavigationManager>();
        IRenderedComponent<TestHost> cut = RenderInHost<OverviewPage>();

        cut.Find("[data-testid=overview-open-registry]").Click();
        Assert.IsTrue(navigation.Uri.EndsWith("/registry", StringComparison.Ordinal), navigation.Uri);

        cut.Find($"[data-testid=open-{latest.PolicyNumber}]").Click();
        Assert.IsTrue(
            navigation.Uri.EndsWith($"/registry/{latest.PolicyId:D}", StringComparison.Ordinal),
            navigation.Uri);
    }

    [TestMethod]
    public void TheOverview_ReadsInRussian()
    {
        Seed();
        LocalizationService localization = Resolve<LocalizationService>();

        try
        {
            localization.SetCulture("ru");

            IRenderedComponent<TestHost> cut = RenderInHost<OverviewPage>();

            Assert.AreEqual("Обзор", Value(cut, "overview-title"));
            Assert.AreEqual("Последние выпущенные", Value(cut, "overview-latest"));
            Assert.AreEqual("По линиям", Value(cut, "overview-by-line"));
        }
        finally
        {
            localization.SetCulture("en");
        }
    }

    /// <summary>The text of a part of the page a reader sees, by its test identifier.</summary>
    private static string Value(IRenderedComponent<TestHost> cut, string testId) =>
        cut.Find($"[data-testid={testId}]").TextContent.Trim();

    /// <summary>The data-testid of every registry row the page rendered, in the order of the document.</summary>
    private static string[] RenderedRows(IRenderedComponent<TestHost> cut) =>
        [.. cut.FindAll("[data-testid^=registry-row-]").Select(row => row.GetAttribute("data-testid")!)];
}
