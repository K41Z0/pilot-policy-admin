using System.Text.Json.Nodes;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The registry store over a browser storage that keeps what is written: several policies, their versions
/// and their journal across a reload, and the three rules the store owns — a number is unique, history is
/// never dropped and a stored file is replayed rather than believed (ARCHITECTURE.md §10.2, §10.6).
/// </summary>
[TestClass]
public sealed class RegistryStoreTests
{
    [TestMethod]
    public async Task Reload_KeepsTheRegistryTheVersionsAndTheJournal()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage before = await Page(application, PolicyRegistryQuery.All);
        List<PolicyAggregate> aggregates = [];
        foreach (PolicyRegistryRow row in before.Rows)
        {
            aggregates.Add((await application.Registry.OpenAsync(row.PolicyId)).Value);
        }

        using ApplicationOverStorage reloaded = application.Reload();
        PolicyRegistryPage after = await Page(reloaded, PolicyRegistryQuery.All);

        Assert.AreEqual(before.Total, after.Total);
        CollectionAssert.AreEquivalent(
            before.Rows.Select(row => row.PolicyNumber).ToList(),
            after.Rows.Select(row => row.PolicyNumber).ToList());

        foreach (PolicyAggregate stored in aggregates)
        {
            Result<PolicyAggregate> opened = await reloaded.Registry.OpenAsync(stored.Policy.PolicyId);

            Assert.IsTrue(opened.IsSuccess, $"{stored.Policy.PolicyNumber}: {opened.Error}");
            Assert.HasCount(stored.Versions.Count, opened.Value.Versions);
            Assert.HasCount(stored.Transactions.Count, opened.Value.Transactions);
            Assert.AreEqual(stored.Policy.Status, opened.Value.Policy.Status);
            Assert.AreEqual(stored.WrittenPremium, opened.Value.WrittenPremium);
            Assert.AreEqual(stored.CurrentVersion.VersionPremium, opened.Value.CurrentVersion.VersionPremium);
        }
    }

    [TestMethod]
    public async Task Add_RefusesAPolicyTheRegistryAlreadyHolds()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage page = await Page(application, PolicyRegistryQuery.All);
        PolicyAggregate stored = (await application.Registry.OpenAsync(page.Rows[0].PolicyId)).Value;

        Result added = await application.Registry.AddAsync(stored);

        Assert.IsTrue(added.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.NumberDuplicate, added.Error!.Code.Value);
    }

    [TestMethod]
    public async Task Save_RefusesAWriteThatDropsAVersion()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyAggregate amended = await Amended(application);
        PolicyAggregate withoutTheLastVersion = amended with
        {
            Versions = [.. amended.Versions.Take(amended.Versions.Count - 1)],
        };

        Result written = await application.Registry.SaveAsync(withoutTheLastVersion);

        Assert.IsTrue(written.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.VersionImmutable, written.Error!.Code.Value);
        Assert.HasCount(amended.Versions.Count, (await application.Registry.OpenAsync(amended.Policy.PolicyId)).Value.Versions);
    }

    [TestMethod]
    public async Task Save_RefusesAWriteThatDropsAJournalEntry()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyAggregate amended = await Amended(application);
        PolicyAggregate withoutTheLastEntry = amended with
        {
            Transactions = [.. amended.Transactions.Take(amended.Transactions.Count - 1)],
        };

        Result written = await application.Registry.SaveAsync(withoutTheLastEntry);

        Assert.IsTrue(written.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.TransactionImmutable, written.Error!.Code.Value);
    }

    [TestMethod]
    public async Task Open_RefusesAStoredFileWhoseAmountWasEdited()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryRow row = (await Page(application, PolicyRegistryQuery.All)).Rows.First(candidate => candidate.Status == PolicyStatus.Issued);
        string key = $"pilot-policy-admin.policy.{row.PolicyId:D}";

        JsonObject file = JsonNode.Parse(application.Storage[key]!)!.AsObject();
        decimal premium = file["versions"]![0]!["premium"]!["versionPremium"]!.GetValue<decimal>();
        file["versions"]![0]!["premium"]!["versionPremium"] = premium + 1000m;
        application.Storage[key] = file.ToJsonString();

        Result<PolicyAggregate> opened = await application.Registry.OpenAsync(row.PolicyId);

        Assert.IsTrue(opened.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.VersionPremiumMismatch, opened.Error!.Code.Value);
    }

    [TestMethod]
    public async Task List_AnswersTheFilterTheOrderAndThePage()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage all = await Page(application, PolicyRegistryQuery.All);
        PolicyRegistryPage cancelled = await Page(application, new PolicyRegistryQuery { Status = PolicyStatus.Cancelled });
        PolicyRegistryPage travel = await Page(application, new PolicyRegistryQuery { LobCode = "LOB_TRAVEL" });
        PolicyRegistryPage firstPage = await Page(application, new PolicyRegistryQuery { Page = 1, PageSize = 2 });
        PolicyRegistryPage secondPage = await Page(application, new PolicyRegistryQuery { Page = 2, PageSize = 2 });
        PolicyRegistryPage byText = await Page(application, new PolicyRegistryQuery { Text = all.Rows[0].PolicyNumber });

        Assert.AreEqual(all.Total, cancelled.Total + all.Rows.Count(row => row.Status != PolicyStatus.Cancelled));
        Assert.IsTrue(cancelled.Rows.All(row => row.Status == PolicyStatus.Cancelled));
        Assert.IsTrue(travel.Rows.All(row => string.Equals(row.LobCode, "LOB_TRAVEL", StringComparison.Ordinal)));
        Assert.HasCount(2, firstPage.Rows);
        Assert.AreEqual(all.Total, firstPage.Total);
        Assert.AreEqual(2, secondPage.Page);
        Assert.IsFalse(firstPage.Rows.Select(row => row.PolicyId).Intersect(secondPage.Rows.Select(row => row.PolicyId)).Any());
        Assert.HasCount(1, byText.Rows);
        Assert.AreEqual(all.Rows[0].PolicyId, byText.Rows[0].PolicyId);
    }

    [TestMethod]
    public async Task Search_FindsTheEntriesOfATypeAndALine_NewestFirst()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        Result<IReadOnlyList<PolicyTransaction>> cancellations = await application.Journal.SearchAsync(
            new PolicyTransactionQuery { Type = PolicyTransactionType.Cancellation });
        Result<IReadOnlyList<PolicyTransaction>> auto = await application.Journal.SearchAsync(
            new PolicyTransactionQuery { LobCode = "LOB_AUTO", Count = 10 });
        Result<IReadOnlyList<PolicyTransaction>> newest = await application.Journal.SearchAsync(
            new PolicyTransactionQuery { Count = 3 });

        Assert.IsTrue(cancellations.IsSuccess, cancellations.Error?.ToString());
        Assert.HasCount(1, cancellations.Value);
        Assert.IsTrue(auto.IsSuccess, auto.Error?.ToString());
        Assert.IsGreaterThanOrEqualTo(2, auto.Value.Count);
        Assert.HasCount(3, newest.Value);
        Assert.IsTrue(
            newest.Value.Zip(newest.Value.Skip(1)).All(pair => pair.First.TransactionDate >= pair.Second.TransactionDate),
            "The journal is not read newest first.");
    }

    [TestMethod]
    public async Task Journal_OfAPolicyTheStoreDoesNotHold_IsNotFound()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        Result<IReadOnlyList<PolicyTransaction>> journal = await application.Journal.ReadJournalAsync(Guid.NewGuid());

        Assert.IsTrue(journal.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.NotFound, journal.Error!.Code.Value);
    }

    [TestMethod]
    public async Task List_ByIssue_AnswersThePoliciesTheRegistryTookInLast()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage byIssue = await Page(application, new PolicyRegistryQuery
        {
            Order = PolicyRegistryOrder.IssuedAt,
            PageSize = PolicyRegistryQuery.MaximumPageSize,
        });

        List<DateTimeOffset> moments = [];
        foreach (PolicyRegistryRow row in byIssue.Rows)
        {
            moments.Add((await application.Registry.OpenAsync(row.PolicyId)).Value.Policy.IssuedAt);
        }

        Assert.HasCount(byIssue.Total, byIssue.Rows);
        Assert.IsTrue(
            moments.Zip(moments.Skip(1)).All(pair => pair.First >= pair.Second),
            "The registry is not read newest issued first.");
        Assert.AreEqual(moments.Max(), moments[0]);
    }

    [TestMethod]
    public async Task Summarize_AnswersThePoliciesOfEachLineAndTheCurrencyOfTheBook()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage all = await Page(application, new PolicyRegistryQuery
        {
            PageSize = PolicyRegistryQuery.MaximumPageSize,
        });
        Result<PolicyRegistrySummary> summary = await application.Registry.SummarizeAsync(
            PolicyRegistryQuery.All,
            application.Clock.Today);

        Assert.IsTrue(summary.IsSuccess, summary.Error?.ToString());
        Assert.AreEqual(all.Total, summary.Value.Policies);
        Assert.AreEqual(all.Rows[0].CurrencyCode, summary.Value.CurrencyCode);
        CollectionAssert.AreEquivalent(
            all.Rows.Select(row => row.LobCode).Distinct(StringComparer.Ordinal).ToList(),
            summary.Value.Lines.Select(line => line.LobCode).ToList());
        Assert.AreEqual(all.Total, summary.Value.Lines.Sum(line => line.Policies));
        Assert.AreEqual(all.Rows.Sum(row => row.InForcePremium), summary.Value.InForcePremium);

        foreach (PolicyRegistryLine line in summary.Value.Lines)
        {
            PolicyRegistryRow[] ofLine = [.. all.Rows.Where(row =>
                string.Equals(row.LobCode, line.LobCode, StringComparison.Ordinal))];

            Assert.AreEqual(ofLine.Length, line.Policies);
            Assert.AreEqual(ofLine.Sum(row => row.InForcePremium), line.InForcePremium);
        }
    }

    [TestMethod]
    public async Task Summarize_OfAnEmptyRegistry_AnswersNoLineAndTheCurrencyOfTheCatalog()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();

        Result<PolicyRegistrySummary> summary = await application.Registry.SummarizeAsync(
            PolicyRegistryQuery.All,
            application.Clock.Today);

        Assert.IsTrue(summary.IsSuccess, summary.Error?.ToString());
        Assert.AreEqual(0, summary.Value.Policies);
        Assert.HasCount(0, summary.Value.Lines);
        Assert.AreEqual(0m, summary.Value.InForcePremium);
        Assert.AreEqual("EUR", summary.Value.CurrencyCode);
    }

    /// <summary>The seeded policy that has been amended, with more than one version.</summary>
    private static async Task<PolicyAggregate> Amended(ApplicationOverStorage application)
    {
        PolicyRegistryPage page = await Page(application, PolicyRegistryQuery.All);
        PolicyRegistryRow row = page.Rows.First(candidate => candidate.CurrentVersionNumber > 1);

        Result<PolicyAggregate> opened = await application.Registry.OpenAsync(row.PolicyId);
        Assert.IsTrue(opened.IsSuccess, opened.Error?.ToString());

        return opened.Value;
    }

    /// <summary>The page the registry answers for a query, on the day of the application.</summary>
    private static async Task<PolicyRegistryPage> Page(ApplicationOverStorage application, PolicyRegistryQuery query)
    {
        Result<PolicyRegistryPage> page = await application.Registry.ListAsync(query, application.Clock.Today);

        Assert.IsTrue(page.IsSuccess, page.Error?.ToString());
        return page.Value;
    }
}
