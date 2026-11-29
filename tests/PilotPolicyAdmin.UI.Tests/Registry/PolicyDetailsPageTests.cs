using Bunit;
using Microsoft.AspNetCore.Components;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.UI.Pages;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The page of a policy: the record, the premium of its current version and its journal
/// (docs/phase2-domain.md §5, §8, §9.3).
/// </summary>
/// <remarks>
/// The page shows the journal of the policy it opened, in the order it was written, with the type from the
/// resource and the sentence the journal stored. The sentence is a stored value, not a label: switching the
/// language translates the column and the type and leaves the sentence the operator wrote as it was.
/// </remarks>
[TestClass]
public sealed class PolicyDetailsPageTests : RegistryUiTestContext
{
    [TestMethod]
    public void ThePolicyPage_ShowsThePolicyAndItsWholeJournal()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.CurrentVersionNumber > 1);
        PolicyAggregate aggregate = Open(row.PolicyId);
        UiText text = Resolve<UiText>();

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), row.PolicyId));

        Assert.AreEqual(row.PolicyNumber, cut.Find("[data-testid=details-number]").TextContent.Trim());
        Assert.AreEqual(text.Status(row.Status), cut.Find("[data-testid=details-status]").TextContent.Trim());
        Assert.AreEqual(text.Reading(row.Reading), cut.Find("[data-testid=details-reading]").TextContent.Trim());
        Assert.AreEqual(
            text.Money(aggregate.CurrentVersion.VersionPremium, aggregate.Policy.CurrencyCode),
            cut.Find("[data-testid=details-version-premium]").TextContent.Trim());
        Assert.AreEqual(
            text.Money(aggregate.WrittenPremium, aggregate.Policy.CurrencyCode),
            cut.Find("[data-testid=details-written]").TextContent.Trim());

        Assert.HasCount(2, cut.FindAll("[data-testid^=journal-row-]"), cut.Markup);
        Assert.AreEqual(
            text.TransactionType(PolicyTransactionType.NewBusiness),
            cut.Find("[data-testid=journal-type-1]").TextContent.Trim());
        Assert.AreEqual(
            text.TransactionType(PolicyTransactionType.Endorsement),
            cut.Find("[data-testid=journal-type-2]").TextContent.Trim());
        Assert.AreEqual(aggregate.Transactions[0].Description, cut.Find("[data-testid=journal-description-1]").TextContent.Trim());
        Assert.AreEqual(
            text.Money(aggregate.Transactions[1].PremiumChange, aggregate.Policy.CurrencyCode),
            cut.Find("[data-testid=journal-premium-2]").TextContent.Trim());
    }

    [TestMethod]
    public void ThePolicyPage_ShowsACancellationAsTheLastEntry_WithItsRefund()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.Status == PolicyStatus.Cancelled);
        PolicyAggregate aggregate = Open(row.PolicyId);
        UiText text = Resolve<UiText>();
        PolicyTransaction cancellation = aggregate.Transactions[^1];

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), row.PolicyId));

        Assert.AreEqual(PolicyTransactionType.Cancellation, cancellation.Type);
        Assert.IsTrue(cancellation.PremiumChange < 0m, "A cancellation refunds.");
        Assert.AreEqual(
            text.TransactionType(PolicyTransactionType.Cancellation),
            cut.Find($"[data-testid=journal-type-{cancellation.Sequence}]").TextContent.Trim());
        Assert.AreEqual(
            text.Money(cancellation.PremiumChange, aggregate.Policy.CurrencyCode),
            cut.Find($"[data-testid=journal-premium-{cancellation.Sequence}]").TextContent.Trim());
        Assert.AreEqual(0m, row.InForcePremium);
    }

    [TestMethod]
    public void TheJournal_TranslatesTheType_AndKeepsTheStoredSentence()
    {
        Seed();
        PolicyRegistryRow row = Rows().First(candidate => candidate.CurrentVersionNumber > 1);
        PolicyAggregate aggregate = Open(row.PolicyId);
        LocalizationService localization = Resolve<LocalizationService>();

        try
        {
            localization.SetCulture("ru");

            IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
                (nameof(PolicyDetails.PolicyId), row.PolicyId));
            UiText text = Resolve<UiText>();

            Assert.AreEqual(text.TransactionType(PolicyTransactionType.Endorsement), cut.Find("[data-testid=journal-type-2]").TextContent.Trim());
            Assert.AreEqual("Изменение", cut.Find("[data-testid=journal-type-2]").TextContent.Trim());
            Assert.AreEqual(aggregate.Transactions[1].Description, cut.Find("[data-testid=journal-description-2]").TextContent.Trim());
            Assert.AreEqual("Журнал", cut.Find(".journal-title").TextContent.Trim());
        }
        finally
        {
            localization.SetCulture("en");
        }
    }

    [TestMethod]
    public void APolicyTheRegistryDoesNotHold_IsReported()
    {
        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), Guid.NewGuid()));

        Assert.HasCount(1, cut.FindAll("[data-testid=details-failure]"), cut.Markup);
        Assert.Contains(Resolve<UiText>()["error.policy.not_found"], cut.Markup);
    }

    [TestMethod]
    public void ThePolicyPage_ReturnsToTheRegistry()
    {
        Seed();
        PolicyRegistryRow row = Rows()[0];
        NavigationManager navigation = Resolve<NavigationManager>();
        IRenderedComponent<TestHost> cut = RenderInHost<PolicyDetails>(
            (nameof(PolicyDetails.PolicyId), row.PolicyId));

        cut.Find("[data-testid=details-back]").Click();

        Assert.IsTrue(navigation.Uri.EndsWith("/registry", StringComparison.Ordinal), navigation.Uri);
    }
}
