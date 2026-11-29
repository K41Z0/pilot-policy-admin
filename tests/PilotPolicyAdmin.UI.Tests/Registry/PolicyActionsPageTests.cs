using Bunit;
using Microsoft.AspNetCore.Components;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.UI.Pages;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The actions of a policy page: the way into the endorsement wizard and the cancellation that ends the cover
/// without deleting the record (docs/phase2-domain.md §8, §10.5).
/// </summary>
/// <remarks>
/// The cancellation is asserted against the registry after the dialog closes: the status of the stored policy,
/// the entry the journal gained and the row the list still answers with. A page that showed a cancelled status
/// without writing it would fail here.
/// </remarks>
[TestClass]
public sealed class PolicyActionsPageTests : RegistryUiTestContext
{
    [TestMethod]
    public void ThePolicyPage_OffersTheEndorsement_AndTheWayIntoIt()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.Status == PolicyStatus.Issued);
        NavigationManager navigation = Resolve<NavigationManager>();

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), row.PolicyId));

        cut.Find("[data-testid=details-endorse]").Click();

        Assert.IsTrue(
            navigation.Uri.EndsWith($"/registry/{row.PolicyId:D}/endorse", StringComparison.Ordinal),
            navigation.Uri);
    }

    [TestMethod]
    public void CancellingFromThePolicyPage_SetsCancelled_AndKeepsThePolicyInTheRegistry()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.Status == PolicyStatus.Issued);
        PolicyAggregate before = Open(row.PolicyId);
        UiText text = Resolve<UiText>();

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), row.PolicyId));

        cut.Find("[data-testid=details-cancel]").Click();
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=cancel-confirm]"), cut.Markup));

        cut.Find("[data-testid=cancel-reason-INSURED_REQUEST]").Click();
        cut.Find("[data-testid=cancel-confirm]").Click();

        // The page reads the record again: the status it shows is the one the store holds.
        cut.WaitForAssertion(() =>
            Assert.AreEqual(text.Status(PolicyStatus.Cancelled), cut.Find("[data-testid=details-status]").TextContent.Trim()));

        PolicyAggregate after = Open(row.PolicyId);
        Assert.AreEqual(PolicyStatus.Cancelled, after.Policy.Status);
        Assert.IsNotNull(after.Policy.Cancellation);

        // No version is written by a cancellation: the content of the policy does not change.
        Assert.AreEqual(before.Versions.Count, after.Versions.Count);

        PolicyTransaction entry = after.Transactions[^1];
        Assert.AreEqual(PolicyTransactionType.Cancellation, entry.Type);
        Assert.AreEqual(RegistryJournalText.Cancellation(PolicyChangeReason.InsuredRequest, null), entry.Description);
        Assert.IsTrue(entry.PremiumChange < 0m, "A cancellation refunds the unearned premium.");

        // The record stays in the registry: the list still answers for it, with its reading of the day.
        PolicyRegistryRow stored = Rows().Single(candidate => candidate.PolicyId == row.PolicyId);
        Assert.AreEqual(PolicyStatus.Cancelled, stored.Status);
        Assert.AreEqual(PolicyReading.Cancelled, stored.Reading);
        Assert.AreEqual(0m, stored.InForcePremium);
    }

    [TestMethod]
    public void TheCancelDialog_IsDismissed_AndThePolicyStaysIssued()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.Status == PolicyStatus.Issued);

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), row.PolicyId));

        cut.Find("[data-testid=details-cancel]").Click();
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=cancel-dismiss]"), cut.Markup));

        cut.Find("[data-testid=cancel-dismiss]").Click();

        cut.WaitForAssertion(() => Assert.HasCount(0, cut.FindAll("[data-testid=cancel-confirm]"), cut.Markup));
        Assert.AreEqual(PolicyStatus.Issued, Open(row.PolicyId).Policy.Status);
    }

    [TestMethod]
    public void ACancelledPolicy_OffersNeitherTheChangeNorTheCancellation()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.Status == PolicyStatus.Cancelled);

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), row.PolicyId));

        Assert.HasCount(0, cut.FindAll("[data-testid=details-endorse]"), cut.Markup);
        Assert.HasCount(0, cut.FindAll("[data-testid=details-cancel]"), cut.Markup);
    }

    [TestMethod]
    public void TheCancellation_IsReadInTheLanguageOfTheReader()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.Status == PolicyStatus.Issued);
        LocalizationService localization = Resolve<LocalizationService>();

        try
        {
            localization.SetCulture("ru");

            IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
                (nameof(PolicyDetails.PolicyId), row.PolicyId));

            Assert.AreEqual("Расторгнуть полис", cut.Find("[data-testid=details-cancel]").TextContent.Trim());

            cut.Find("[data-testid=details-cancel]").Click();
            cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=cancel-confirm]"), cut.Markup));

            Assert.Contains("Прекратить покрытие", cut.Markup);
            Assert.Contains("По заявлению страхователя", cut.Markup);
        }
        finally
        {
            localization.SetCulture("en");
        }
    }
}
