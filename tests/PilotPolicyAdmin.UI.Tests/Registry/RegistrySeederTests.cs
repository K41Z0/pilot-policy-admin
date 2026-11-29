using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The seeded book of the pilot: a registry with more than one policy in it, across the three lines, with a
/// version chain and a journal, written once and never over a registry that holds something
/// (docs/phase2-domain.md §5).
/// </summary>
[TestClass]
public sealed class RegistrySeederTests
{
    [TestMethod]
    public async Task Seeding_WritesABookOfEveryLine_WithAChainAndACancellation()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();

        Result seeded = await application.SeedAsync();
        Assert.IsTrue(seeded.IsSuccess, seeded.Error?.ToString());

        PolicyRegistryPage page = await Page(application);

        Assert.IsTrue(page.Total >= 3, $"The book holds {page.Total} policies; a registry is more than one.");
        Assert.HasCount(3, page.Rows.Select(row => row.LobCode).Distinct(StringComparer.Ordinal).ToList());
        Assert.IsTrue(page.Rows.Any(row => row.Status == PolicyStatus.Cancelled), "The book holds no cancelled policy.");
        Assert.IsTrue(page.Rows.Any(row => row.Reading == PolicyReading.NotYetEffective), "The book holds no future term.");
        Assert.IsTrue(page.Rows.Any(row => row.CurrentVersionNumber > 1), "The book holds no amended policy.");
        Assert.IsTrue(page.Rows.All(row => row.VersionPremium > 0m), "A seeded policy is priced at zero.");
        Assert.IsTrue(
            page.Rows.Where(row => row.Reading == PolicyReading.InForce).All(row => row.InForcePremium > 0m),
            "A policy in force is not in the premium in force.");
    }

    [TestMethod]
    public async Task Seeding_StoresAPolicyThatReplaysTheJournalOfItsVersions()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage page = await Page(application);
        foreach (PolicyRegistryRow row in page.Rows)
        {
            Result<PolicyAggregate> opened = await application.Registry.OpenAsync(row.PolicyId);

            Assert.IsTrue(opened.IsSuccess, $"{row.PolicyNumber}: {opened.Error}");
            Assert.HasCount(row.CurrentVersionNumber, opened.Value.Versions);
            Assert.IsGreaterThanOrEqualTo(opened.Value.Versions.Count, opened.Value.Transactions.Count);
        }
    }

    [TestMethod]
    public async Task Seeding_WritesTheNewBusinessAndTheChangeOfAnAmendedPolicy()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage page = await Page(application);
        PolicyRegistryRow amended = page.Rows.First(row => row.CurrentVersionNumber > 1);
        IReadOnlyList<PolicyTransaction> journal = await Journal(application, amended.PolicyId);

        Assert.HasCount(2, journal);
        Assert.AreEqual(PolicyTransactionType.NewBusiness, journal[0].Type);
        Assert.AreEqual(PolicyTransactionType.Endorsement, journal[1].Type);
        Assert.AreNotEqual(journal[0].PremiumChange, journal[1].PremiumChange);
        Assert.AreEqual(amended.WrittenPremium, journal.Sum(entry => entry.PremiumChange));
    }

    [TestMethod]
    public async Task Seeding_KeepsACancelledPolicyInTheBook_WithItsRefund()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage page = await Page(application);
        PolicyRegistryRow cancelled = page.Rows.First(row => row.Status == PolicyStatus.Cancelled);
        IReadOnlyList<PolicyTransaction> journal = await Journal(application, cancelled.PolicyId);

        Assert.AreEqual(PolicyReading.Cancelled, cancelled.Reading);
        Assert.AreEqual(0m, cancelled.InForcePremium);
        Assert.IsGreaterThan(0m, cancelled.RefundedPremium);
        Assert.AreEqual(PolicyTransactionType.Cancellation, journal[^1].Type);
        Assert.AreEqual(-cancelled.RefundedPremium, journal[^1].PremiumChange);
        Assert.HasCount(1, (await application.Registry.OpenAsync(cancelled.PolicyId)).Value.Versions);
    }

    [TestMethod]
    public async Task Seeding_LeavesARegistryThatAlreadyHoldsAPolicyAsItIs()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage first = await Page(application);
        IReadOnlyList<string> keys = [.. application.Storage.Keys.Order(StringComparer.Ordinal)];
        string stored = application.Storage[keys[0]]!;

        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage second = await Page(application);
        Assert.AreEqual(first.Total, second.Total);
        Assert.HasCount(keys.Count, [.. application.Storage.Keys]);
        Assert.AreEqual(stored, application.Storage[keys[0]]);
    }

    /// <summary>The first page of the registry, as the application reads it on its own day.</summary>
    private static async Task<PolicyRegistryPage> Page(ApplicationOverStorage application)
    {
        Result<PolicyRegistryPage> page = await application.Registry.ListAsync(
            PolicyRegistryQuery.All,
            application.Clock.Today);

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
