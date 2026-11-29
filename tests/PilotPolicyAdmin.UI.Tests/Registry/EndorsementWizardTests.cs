using Bunit;
using Microsoft.AspNetCore.Components;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.UI.Pages;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The wizard of an endorsement: the policy it amends, the kind of change, the change with its premium, and
/// the confirmation that writes the next version (docs/phase2-domain.md §7, §9).
/// </summary>
/// <remarks>
/// The page is rendered over the real registry adapter and the seeded book, so what a test asserts about the
/// result is read back from the storage the application wrote — a new version and its transaction — and never
/// from the markup that claims it. The premium of the change is compared with the entry the journal keeps: a
/// wizard that shows one amount and writes another would fail here.
/// </remarks>
[TestClass]
public sealed class EndorsementWizardTests : RegistryUiTestContext
{
    /// <summary>A coverage of the auto line the seeded policies do not carry: the change these tests make.</summary>
    private const string AddedCoverage = "AUTO_UM";

    [TestMethod]
    public void TheWizard_AddsACoverage_AndWritesTheNextVersionWithItsTransaction()
    {
        Seed();
        PolicyRegistryRow row = IssuedOnce("LOB_AUTO");
        PolicyAggregate before = Open(row.PolicyId);

        IRenderedComponent<TestHost> cut = RenderInHost<EndorsementWizard>(
            (nameof(EndorsementWizard.PolicyId), (Guid?)row.PolicyId));

        Assert.AreEqual(row.PolicyNumber, cut.Find("[data-testid=endorsement-policy]").TextContent.Trim());
        Assert.HasCount(0, cut.FindAll($"[data-testid=coverage-{AddedCoverage}]"), "The wizard opens on the kind of change.");

        cut.Find("[data-testid=change-type-COVERAGE]").Click();
        cut.WaitForAssertion(() =>
            Assert.HasCount(1, cut.FindAll($"[data-testid=coverage-{AddedCoverage}]"), cut.Markup));

        cut.Find($"[data-testid=coverage-{AddedCoverage}]").Click();
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=premium-next]"), cut.Markup));

        decimal previewChange = previewChangeOf(cut);
        Assert.IsTrue(previewChange > 0m, "Adding a coverage raises the premium of the change.");

        Next(cut);
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=endorsement-item-COVERAGE]"), cut.Markup));
        Assert.AreEqual(
            RegistryJournalText.CoverageAdded(AddedCoverage),
            cut.Find("[data-testid=endorsement-item-COVERAGE]").TextContent.Trim());

        cut.Find("[data-testid=endorsement-apply]").Click();

        PolicyAggregate after = Open(row.PolicyId);
        Assert.HasCount(2, after.Versions);
        Assert.HasCount(2, after.Transactions);
        Assert.AreEqual(2, after.Policy.CurrentVersionNumber);
        Assert.AreEqual(before.CurrentVersion.VersionPremium, after.Versions[0].VersionPremium);
        Assert.AreEqual(before.CurrentVersion.Content.Coverages.Count, after.Versions[0].Content.Coverages.Count);
        Assert.IsTrue(
            after.CurrentVersion.Content.Coverages.Any(coverage => string.Equals(coverage.Code, AddedCoverage, StringComparison.Ordinal)),
            "The new version carries the coverage the wizard added.");

        PolicyTransaction entry = after.Transactions[^1];
        Assert.AreEqual(PolicyTransactionType.Endorsement, entry.Type);
        Assert.AreEqual(2, entry.VersionNumber);
        Assert.AreEqual(previewChange, entry.PremiumChange, "The amount shown before confirming is the amount recorded.");
        Assert.AreEqual(RegistryJournalText.CoverageAdded(AddedCoverage), entry.Description);
        Assert.HasCount(1, entry.Endorsement!.Items);
        Assert.AreEqual(EndorsementChangeType.Coverage, entry.Endorsement.Items[0].ChangeType);
        Assert.AreEqual(EndorsementAction.Add, entry.Endorsement.Items[0].Action);
    }

    [TestMethod]
    public void TheWizard_ChangesALimit_AndThePremiumIsReRatedBeforeItIsWritten()
    {
        Seed();
        PolicyRegistryRow row = IssuedOnce("LOB_AUTO");
        PolicyAggregate before = Open(row.PolicyId);
        (Coverage coverage, LimitSet other) = CoverageWithAnotherLimitSet(before);

        IRenderedComponent<TestHost> cut = RenderInHost<EndorsementWizard>(
            (nameof(EndorsementWizard.PolicyId), (Guid?)row.PolicyId));

        cut.Find("[data-testid=change-type-LIMIT]").Click();
        cut.WaitForAssertion(() =>
            Assert.HasCount(1, cut.FindAll($"[data-testid=limit-{coverage.Code}-{other.Key}]"), cut.Markup));

        cut.Find($"[data-testid=limit-{coverage.Code}-{other.Key}]").Click();
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=premium-next]"), cut.Markup));

        decimal previewChange = previewChangeOf(cut);
        Assert.AreNotEqual(0m, previewChange, "Another limit set is another price.");

        Next(cut);
        cut.Find("[data-testid=endorsement-apply]").Click();

        PolicyAggregate after = Open(row.PolicyId);
        PolicyTransaction entry = after.Transactions[^1];

        Assert.AreEqual(PolicyTransactionType.Endorsement, entry.Type);
        Assert.AreEqual(EndorsementChangeType.Limit, entry.Endorsement!.Items[0].ChangeType);
        Assert.AreEqual(previewChange, entry.PremiumChange, "The amount shown before confirming is the amount recorded.");
        Assert.AreNotEqual(before.CurrentVersion.VersionPremium, after.CurrentVersion.VersionPremium);
        Assert.AreEqual(
            other.Limits[0].Amount,
            after.CurrentVersion.Content.Coverages.Single(candidate => candidate.CoverageId == coverage.CoverageId).Limits[0].Amount);
    }

    [TestMethod]
    public void TheWizard_IsReadInTheLanguageOfTheReader()
    {
        Seed();
        PolicyRegistryRow row = IssuedOnce("LOB_AUTO");
        LocalizationService localization = Resolve<LocalizationService>();

        try
        {
            localization.SetCulture("ru");

            IRenderedComponent<TestHost> cut = RenderInHost<EndorsementWizard>(
                (nameof(EndorsementWizard.PolicyId), (Guid?)row.PolicyId));

            Assert.AreEqual("Изменить полис", cut.Find("[data-testid=endorsement-title]").TextContent.Trim());
            Assert.Contains("Тип изменения", cut.Markup);
            Assert.Contains("Премия изменения", cut.Markup);

            cut.Find("[data-testid=change-type-COVERAGE]").Click();

            cut.WaitForAssertion(() =>
                Assert.HasCount(1, cut.FindAll($"[data-testid=coverage-{AddedCoverage}]"), cut.Markup));
            Assert.Contains("Добавьте покрытие", cut.Markup);
        }
        finally
        {
            localization.SetCulture("en");
        }
    }

    [TestMethod]
    public void TheWizard_AfterTheChangeIsWritten_StartsTheNextOneFromTheVersionItWrote()
    {
        Seed();
        PolicyRegistryRow row = IssuedOnce("LOB_AUTO");

        IRenderedComponent<TestHost> first = RenderInHost<EndorsementWizard>(
            (nameof(EndorsementWizard.PolicyId), (Guid?)row.PolicyId));

        first.Find("[data-testid=change-type-COVERAGE]").Click();
        first.WaitForAssertion(() =>
            Assert.HasCount(1, first.FindAll($"[data-testid=coverage-{AddedCoverage}]"), first.Markup));
        first.Find($"[data-testid=coverage-{AddedCoverage}]").Click();
        first.WaitForAssertion(() => Assert.HasCount(1, first.FindAll("[data-testid=premium-next]"), first.Markup));

        Next(first);
        first.Find("[data-testid=endorsement-apply]").Click();

        PolicyAggregate written = Open(row.PolicyId);
        Assert.AreEqual(2, written.Policy.CurrentVersionNumber);
        UiText text = Resolve<UiText>();

        // The page a reader is left on reads the version the change wrote — not the one before it — and the
        // change is written rather than pending: a wizard that kept it would offer to write it twice.
        first.WaitForAssertion(() => Assert.AreEqual(
            text.Money(written.CurrentVersion.VersionPremium, row.CurrencyCode),
            first.Find("[data-testid=premium-current]").TextContent.Trim()));
        Assert.HasCount(1, first.FindAll("[data-testid=endorsement-nochange]"), first.Markup);
        Assert.HasCount(0, first.FindAll("[data-testid=endorsement-item-COVERAGE]"), "The change is written, not pending.");
        Assert.IsNull(Resolve<EndorsementSession>().ChangeType, "The next change starts from the kind of change, unchosen.");
    }

    [TestMethod]
    public void TheWizard_OfACancelledPolicy_OffersNoChange()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.Status == PolicyStatus.Cancelled);

        IRenderedComponent<TestHost> cut = RenderInHost<EndorsementWizard>(
            (nameof(EndorsementWizard.PolicyId), (Guid?)row.PolicyId));

        Assert.HasCount(1, cut.FindAll("[data-testid=endorsement-not-issued]"), cut.Markup);
        Assert.HasCount(0, cut.FindAll("[data-testid=endorsement-progress]"), "A cancelled policy is read, not amended.");
    }

    [TestMethod]
    public void ThePicker_OffersOnlyTheIssuedPolicies()
    {
        Seed();
        int issued = Rows(new PolicyRegistryQuery { Status = PolicyStatus.Issued }).Count;

        IRenderedComponent<TestHost> cut = RenderInHost<EndorsementWizard>();

        Assert.HasCount(1, cut.FindAll("[data-testid=registry-table]"), cut.Markup);
        Assert.HasCount(issued, cut.FindAll("[data-testid^=registry-row-]"), cut.Markup);
        Assert.HasCount(0, cut.FindAll("[data-testid^=picker-loading]"), cut.Markup);
    }

    [TestMethod]
    public void ThePicker_OpensTheWizardOfThePolicyItChose()
    {
        Seed();
        PolicyRegistryRow row = IssuedOnce("LOB_AUTO");
        NavigationManager navigation = Resolve<NavigationManager>();

        IRenderedComponent<TestHost> cut = RenderInHost<EndorsementWizard>();

        cut.Find($"[data-testid=open-{row.PolicyNumber}]").Click();

        Assert.IsTrue(
            navigation.Uri.EndsWith($"/registry/{row.PolicyId:D}/endorse", StringComparison.Ordinal),
            navigation.Uri);
    }

    /// <summary>A policy of a line the registry holds, issued and unamended.</summary>
    private PolicyRegistryRow IssuedOnce(string lobCode) =>
        Rows(new PolicyRegistryQuery { Status = PolicyStatus.Issued, LobCode = lobCode })
            .First(candidate => candidate.CurrentVersionNumber == 1);

    /// <summary>A coverage of the policy with a limit set that is not the one it carries.</summary>
    private (Coverage Coverage, LimitSet Other) CoverageWithAnotherLimitSet(PolicyAggregate policy)
    {
        ILineCatalog catalog = Resolve<ILineCatalog>();
        LineDefinition line = catalog.Lines.Single(candidate =>
            string.Equals(candidate.Code, policy.Policy.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == policy.Policy.CatalogVersion);

        foreach (Coverage coverage in policy.CurrentVersion.Content.Coverages)
        {
            CoverageDefinition? definition = line.FindCoverage(coverage.Code);
            if (definition is { LimitSets.Count: > 1 })
            {
                string? current = LimitSetMatcher.Find(definition, coverage);
                return (coverage, definition.LimitSets.First(set => set.Key != current));
            }
        }

        throw new InvalidOperationException("The policy holds no coverage with more than one limit set.");
    }

    /// <summary>The change of premium the panel shows, as the amount it is.</summary>
    private static decimal previewChangeOf(IRenderedComponent<TestHost> cut)
    {
        string shown = cut.Find("[data-testid=premium-change]").TextContent.Trim();
        string digits = shown.Replace("+", string.Empty, StringComparison.Ordinal);
        string amount = digits[..digits.IndexOf(' ')].Replace(" ", string.Empty, StringComparison.Ordinal);

        return decimal.Parse(amount, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Moves the wizard to its next step.</summary>
    private static void Next(IRenderedComponent<TestHost> cut) =>
        cut.Find("[data-testid=endorsement-next]").Click();
}
