using Bunit;
using Microsoft.AspNetCore.Components;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.UI.Services;
using RegistryPage = PilotPolicyAdmin.UI.Pages.Registry;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The registry page: the book of the pilot, the filters and the search a reader works it with, and the way
/// into a policy (docs/phase2-domain.md §5, §12).
/// </summary>
/// <remarks>
/// The page reads the registry through its port, so every expectation here is computed from the policies the
/// application holds in the test's storage — never from the markup the page happens to render. The seeded book
/// gives the list more than one line, more than one status and an amended policy, which is what the filters
/// and the search are for.
/// </remarks>
[TestClass]
public sealed class RegistryPageTests : RegistryUiTestContext
{
    [TestMethod]
    public void TheRegistry_ShowsEveryPolicyOfTheSeededBook()
    {
        Seed();
        IReadOnlyList<PolicyRegistryRow> rows = Rows();

        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();
        UiText text = Resolve<UiText>();

        Assert.IsTrue(rows.Count >= 3, "The seeded book is a registry, not a policy.");
        Assert.HasCount(3, [.. rows.Select(row => row.LobCode).Distinct(StringComparer.Ordinal)]);
        CollectionAssert.AreEqual(RowIds(rows), Rendered(cut));
        Assert.Contains(text.Format("registry.total", rows.Count), cut.Find("[data-testid=registry-total]").TextContent);

        foreach (PolicyRegistryRow row in rows)
        {
            Assert.AreEqual(
                row.PolicyNumber,
                cut.Find($"[data-testid=registry-number-{row.PolicyNumber}]").TextContent.Trim());
        }
    }

    [TestMethod]
    public void TheLineFilter_KeepsTheRowsOfTheLine()
    {
        Seed();
        IReadOnlyList<PolicyRegistryRow> expected = Rows(new PolicyRegistryQuery { LobCode = "LOB_AUTO" });
        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();

        cut.Find("[data-testid=filter-line-LOB_AUTO]").Click();

        cut.WaitForAssertion(() => CollectionAssert.AreEqual(RowIds(expected), Rendered(cut)));
        Assert.IsTrue(expected.Count > 0, "The book holds no auto policy to filter for.");
        Assert.IsTrue(expected.All(row => string.Equals(row.LobCode, "LOB_AUTO", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheStatusFilter_KeepsTheCancelledPolicy()
    {
        Seed();
        IReadOnlyList<PolicyRegistryRow> expected = Rows(new PolicyRegistryQuery { Status = PolicyStatus.Cancelled });
        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();

        cut.Find("[data-testid=filter-status-cancelled]").Click();

        cut.WaitForAssertion(() => CollectionAssert.AreEqual(RowIds(expected), Rendered(cut)));
        Assert.IsTrue(expected.All(row => row.Status == PolicyStatus.Cancelled));
        Assert.AreEqual(
            Resolve<UiText>().Reading(PolicyReading.Cancelled),
            cut.Find($"[data-testid=registry-row-{expected[0].PolicyNumber}] td:nth-child(5)").TextContent.Trim());
    }

    [TestMethod]
    public void TheFiltersCombine_LineAndStatus()
    {
        Seed();
        IReadOnlyList<PolicyRegistryRow> expected = Rows(new PolicyRegistryQuery
        {
            LobCode = "LOB_PROPERTY",
            Status = PolicyStatus.Cancelled,
        });

        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();

        cut.Find("[data-testid=filter-line-LOB_PROPERTY]").Click();
        cut.Find("[data-testid=filter-status-cancelled]").Click();

        cut.WaitForAssertion(() => CollectionAssert.AreEqual(RowIds(expected), Rendered(cut)));
    }

    [TestMethod]
    public void TheSearch_FindsAPolicyByItsNumber()
    {
        Seed();
        PolicyRegistryRow target = Rows().First(row => string.Equals(row.LobCode, "LOB_AUTO", StringComparison.Ordinal));
        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();

        cut.Find("[data-testid=registry-search]").Input(target.PolicyNumber);

        cut.WaitForAssertion(() => CollectionAssert.AreEqual(RowIds([target]), Rendered(cut)));
    }

    [TestMethod]
    public void ASearchThatMatchesNothing_SaysSo()
    {
        Seed();
        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();

        cut.Find("[data-testid=registry-search]").Input("NO-SUCH-POLICY");

        cut.WaitForAssertion(() =>
            Assert.HasCount(1, cut.FindAll("[data-testid=registry-empty]"), cut.Markup));
        Assert.Contains(Resolve<UiText>()["registry.empty"], cut.Markup);
    }

    [TestMethod]
    public void OpeningARow_NavigatesToThePolicyPage()
    {
        Seed();
        PolicyRegistryRow row = Rows()[0];
        NavigationManager navigation = Resolve<NavigationManager>();
        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();

        cut.Find($"[data-testid=open-{row.PolicyNumber}]").Click();

        Assert.IsTrue(
            navigation.Uri.EndsWith($"/registry/{row.PolicyId:D}", StringComparison.Ordinal),
            navigation.Uri);
    }

    [TestMethod]
    public void AnIssuedPolicy_AppearsInTheRegistry()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        Assert.IsTrue(session.Report is { IsValid: true }, string.Join(" ", session.Report?.Issues ?? []));
        Assert.IsTrue(session.Bind().IsSuccess, session.Failure?.ToString());
        Result issued = Issue(session);
        Assert.IsTrue(issued.IsSuccess, issued.Error?.ToString());

        IRenderedComponent<TestHost> cut = RenderInHost<RegistryPage>();

        Assert.HasCount(1, cut.FindAll($"[data-testid=registry-row-{session.Draft!.PolicyNumber}]"), cut.Markup);
        Assert.Contains(session.Draft.PolicyNumber!, cut.Markup);
    }

    /// <summary>The identifiers of the rows a registry query answers with, in the order of the table.</summary>
    private static string[] RowIds(IEnumerable<PolicyRegistryRow> rows) =>
        [.. rows.Select(row => $"registry-row-{row.PolicyNumber}").Order(StringComparer.Ordinal)];

    /// <summary>The data-testid of every rendered row, in the order of the document.</summary>
    private static string[] Rendered(IRenderedComponent<TestHost> cut) =>
        [.. cut.FindAll("[data-testid^=registry-row-]")
            .Select(row => row.GetAttribute("data-testid")!)
            .Order(StringComparer.Ordinal)];
}
