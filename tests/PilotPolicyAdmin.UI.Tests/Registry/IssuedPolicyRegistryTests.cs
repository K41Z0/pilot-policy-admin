using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The acceptance of the registry: a policy the wizard issues enters the registry, and a reload of the page
/// keeps the registry, its versions and its journal (docs/phase2-domain.md §4.1, §6.1, §8.1).
/// </summary>
/// <remarks>
/// The tests drive the wizard the way a reader does — the quote, the bind, the issue — and then ask the
/// registry, in a second session over the same storage, what it holds. Nothing is written to the store by
/// hand: if the registry shows a policy, the configuration root connected the issue to the store.
/// </remarks>
[TestClass]
public sealed class IssuedPolicyRegistryTests
{
    [TestMethod]
    public async Task AnIssuedPolicy_EntersTheRegistryWithItsNumberAndItsNewBusinessEntry()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        WizardSession session = await IssuedAsync(application);

        PolicyRegistryPage page = await Page(application, PolicyRegistryQuery.All);

        Assert.AreEqual(1, page.Total);
        PolicyRegistryRow row = page.Rows[0];
        Assert.AreEqual(session.Draft!.PolicyId, row.PolicyId);
        Assert.AreEqual(session.Draft.PolicyNumber, row.PolicyNumber);
        Assert.AreEqual("LOB_AUTO", row.LobCode);
        Assert.AreEqual(PolicyStatus.Issued, row.Status);
        Assert.AreEqual(PolicyReading.InForce, row.Reading);
        Assert.AreEqual(session.Premium!.Total, row.VersionPremium);
        Assert.AreEqual(session.Premium.Total, row.WrittenPremium);
        Assert.AreEqual(1, row.CurrentVersionNumber);

        IReadOnlyList<PolicyTransaction> journal = await Journal(application, row.PolicyId);
        Assert.HasCount(1, journal);
        Assert.AreEqual(PolicyTransactionType.NewBusiness, journal[0].Type);
        Assert.AreEqual(session.Premium.Total, journal[0].PremiumChange);
    }

    [TestMethod]
    public async Task AnIssuedPolicy_SurvivesAReload_WithItsVersionAndItsJournal()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        WizardSession session = await IssuedAsync(application);

        using ApplicationOverStorage reloaded = application.Reload();
        PolicyRegistryPage page = await Page(reloaded, PolicyRegistryQuery.All);

        Assert.AreEqual(1, page.Total);
        Assert.AreEqual(session.Draft!.PolicyNumber, page.Rows[0].PolicyNumber);

        Result<PolicyAggregate> opened = await reloaded.Registry.OpenAsync(session.Draft.PolicyId);

        Assert.IsTrue(opened.IsSuccess, opened.Error?.ToString());
        Assert.HasCount(1, opened.Value.Versions);
        Assert.HasCount(1, opened.Value.Transactions);
        Assert.AreEqual(session.Premium!.Total, opened.Value.CurrentVersion.VersionPremium);
        Assert.AreEqual(session.Draft.PolicyNumber, opened.Value.Policy.PolicyNumber);
    }

    [TestMethod]
    public async Task TheStoredPolicy_IsTheFileOfTheIssuedDraft()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        WizardSession session = await IssuedAsync(application);

        Result<PolicyAggregate> opened = await application.Registry.OpenAsync(session.Draft!.PolicyId);

        Assert.IsTrue(opened.IsSuccess, opened.Error?.ToString());
        Assert.AreEqual(session.Draft.PolicyNumber, opened.Value.Policy.PolicyNumber);
        Assert.AreEqual(session.Draft.QuoteNumber, opened.Value.Policy.QuoteNumber);
        Assert.AreEqual(session.Draft.EffectiveDate, opened.Value.Policy.Term.EffectiveDate);
        Assert.AreEqual(session.Draft.ExpirationDate, opened.Value.Policy.Term.ExpirationDate);
        Assert.AreEqual(session.Draft.Parties.Count, opened.Value.CurrentVersion.Content.Parties.Count);
        Assert.AreEqual(session.Draft.Objects.Count, opened.Value.CurrentVersion.Content.Objects.Count);
        Assert.AreEqual(session.Draft.ActiveCoverages.Count, opened.Value.CurrentVersion.Content.Coverages.Count);
        Assert.AreEqual(session.Draft.Answers.Count, opened.Value.CurrentVersion.Content.Answers.Count);
    }

    [TestMethod]
    public async Task AIssueThatIsRefused_LeavesTheRegistryAsItWas()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        WizardSession session = await IssuedAsync(application);

        Result again = await session.IssueAsync();

        Assert.IsTrue(again.IsFailure);
        Assert.AreEqual(PolicyRuleCodes.StatusInvalid, again.Error!.Code.Value);
        PolicyRegistryPage page = await Page(application, PolicyRegistryQuery.All);
        Assert.AreEqual(1, page.Total);
        Assert.HasCount(1, (await application.Registry.OpenAsync(session.Draft!.PolicyId)).Value.Transactions);
    }

    /// <summary>Fills a quote of the auto line, binds it and issues it, as the review step does.</summary>
    private static async Task<WizardSession> IssuedAsync(ApplicationOverStorage application)
    {
        WizardSession session = application.Session;
        QuoteFlow.Complete(session, "LOB_AUTO");
        Assert.IsTrue(session.Report is { IsValid: true }, string.Join(" ", session.Report?.Issues ?? []));
        Assert.IsTrue(session.Bind().IsSuccess, session.Failure?.ToString());

        Result issued = await session.IssueAsync();
        Assert.IsTrue(issued.IsSuccess, issued.Error?.ToString());

        return session;
    }

    /// <summary>The page the registry answers for a query, on the day of the application.</summary>
    private static async Task<PolicyRegistryPage> Page(ApplicationOverStorage application, PolicyRegistryQuery query)
    {
        Result<PolicyRegistryPage> page = await application.Registry.ListAsync(query, application.Clock.Today);

        Assert.IsTrue(page.IsSuccess, page.Error?.ToString());
        return page.Value;
    }

    /// <summary>The journal of a policy, as the application reads it.</summary>
    private static async Task<IReadOnlyList<PolicyTransaction>> Journal(ApplicationOverStorage application, Guid policyId)
    {
        Result<IReadOnlyList<PolicyTransaction>> journal = await application.Journal.ReadJournalAsync(policyId);

        Assert.IsTrue(journal.IsSuccess, journal.Error?.ToString());
        return journal.Value;
    }
}
