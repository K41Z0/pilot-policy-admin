using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Tests.Registry;

/// <summary>
/// The use cases of the registry against an in-memory fake of the ports: registering an issued policy,
/// opening it, endorsing it, cancelling it and reading the overview (docs/phase2-domain.md §12).
/// </summary>
/// <remarks>
/// A use case is tested with fakes of its own ports, never with the mock adapters, which is how the ports are
/// proven sufficient (ARCHITECTURE.md §4.5): if a use case needed something the port does not offer, this
/// test could not be written.
/// </remarks>
[TestClass]
public sealed class RegistryUseCaseTests
{
    [TestMethod]
    public async Task RegisterIssuedPolicy_WritesVersionOneAndTheNewBusinessEntry()
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        RegisterIssuedPolicy useCase = new(
            repository,
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(600.00m)),
            new TestClock(RegistryFixture.IssuedAt));

        IssuedPolicy policy = (await useCase.ExecuteAsync(RegistryFixture.Draft(line), "New business", "operator")).ShouldSucceed();

        Assert.AreEqual(PolicyStatus.Issued, policy.Status);
        Assert.AreEqual(RegistryFixture.PolicyNumber, policy.PolicyNumber);
        Assert.HasCount(1, repository.Policies);

        PolicyAggregate stored = repository.Policies.Single();
        Assert.AreEqual(1, stored.CurrentVersion.VersionNumber);
        Assert.AreEqual(PolicyTransactionType.NewBusiness, stored.Transactions[0].Type);
        Assert.AreEqual(600.00m, stored.Transactions[0].PremiumChange);
    }

    [TestMethod]
    public async Task RegisterIssuedPolicy_RefusesANumberTheRegistryAlreadyHolds()
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        RegisterIssuedPolicy useCase = new(
            repository,
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(600.00m)),
            new TestClock(RegistryFixture.IssuedAt));

        Error error = (await useCase.ExecuteAsync(RegistryFixture.Draft(line), "New business", "operator")).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NumberDuplicate, error.Code.Value);
    }

    [TestMethod]
    public async Task RegisterIssuedPolicy_RefusesADraftThatIsNotIssued()
    {
        LineDefinition line = RegistryFixture.Line();
        Policy draft = RegistryFixture.Draft(line);
        Policy bound = RegistryFixture.DraftButBound(line);
        RegisterIssuedPolicy useCase = new(
            new InMemoryPolicyRepository(),
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(600.00m)),
            new TestClock(RegistryFixture.IssuedAt));

        Assert.AreEqual(PolicyStatus.Issued, draft.Status);
        Error error = (await useCase.ExecuteAsync(bound, "New business", "operator")).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NotIssued, error.Code.Value);
    }

    [TestMethod]
    public async Task OpenPolicy_ReadsThePolicyAndItsReadings()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        OpenPolicy useCase = new(repository, new TestClock(RegistryFixture.EndorsedAt));

        OpenedPolicy opened = (await useCase.ExecuteAsync(RegistryFixture.PolicyId)).ShouldSucceed();

        Assert.AreEqual(PolicyReading.InForce, opened.Reading);
        Assert.AreEqual(1, opened.CurrentVersion.VersionNumber);
        Assert.AreEqual(600.00m, opened.InForcePremium);
        Assert.AreEqual(600.00m, opened.WrittenPremium);
        Assert.AreEqual(452.05m, opened.UnearnedPremium);
        Assert.AreEqual(147.95m, opened.EarnedPremium);
        Assert.AreEqual(new DateOnly(2027, 4, 1), opened.AsOf);
    }

    [TestMethod]
    public async Task OpenPolicy_NamesAMissingPolicy()
    {
        OpenPolicy useCase = new(new InMemoryPolicyRepository(), new TestClock(RegistryFixture.EndorsedAt));

        Error error = (await useCase.ExecuteAsync(RegistryFixture.PolicyId)).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NotFound, error.Code.Value);
    }

    [TestMethod]
    public async Task CancelPolicy_WritesTheEntryAndKeepsTheRecord()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        CancelPolicy useCase = new(repository, new TestClock(RegistryFixture.CancelledAt));

        OpenedPolicy cancelled = (await useCase.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            "operator")).ShouldSucceed();

        Assert.AreEqual(PolicyReading.Cancelled, cancelled.Reading);
        Assert.HasCount(2, cancelled.Aggregate.Transactions);
        Assert.HasCount(1, repository.Policies.Single().Versions);
        Assert.AreEqual(-302.47m, cancelled.Aggregate.Transactions[1].PremiumChange);
        Assert.AreEqual(297.53m, cancelled.WrittenPremium);
    }

    [TestMethod]
    public async Task ApplyEndorsement_CreatesTheNextVersionAndItsEntry()
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        ApplyEndorsement useCase = new(
            repository,
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(720.00m)),
            new TestClock(RegistryFixture.EndorsedAt));

        EndorsementRequest request = new()
        {
            Items =
            [
                new EndorsementItem
                {
                    ChangeType = EndorsementChangeType.Limit,
                    Action = EndorsementAction.Modify,
                    TargetId = RegistryFixture.CoverageId,
                    Description = "Raised property damage liability to 200 000",
                },
            ],
            Content = RegistryFixture.Content(200000m),
            Reason = PolicyChangeReason.InsuredRequest,
            Description = "Raised property damage liability",
            CreatedBy = "operator",
        };

        OpenedPolicy endorsed = (await useCase.ExecuteAsync(RegistryFixture.PolicyId, request)).ShouldSucceed();

        Assert.AreEqual(2, endorsed.CurrentVersion.VersionNumber);
        Assert.AreEqual(542.47m, endorsed.CurrentVersion.VersionPremium);
        Assert.AreEqual(90.42m, endorsed.Aggregate.Transactions[1].PremiumChange);
        Assert.AreEqual(2, repository.Policies.Single().Versions.Count);
    }

    [TestMethod]
    public async Task ApplyEndorsement_RefusesACoverageTheCatalogDoesNotPrice()
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        ApplyEndorsement useCase = new(
            repository,
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(720.00m)),
            new TestClock(RegistryFixture.EndorsedAt));

        // A limit the catalog does not publish: the resulting version is not a policy of the line.
        EndorsementRequest request = new()
        {
            Items =
            [
                new EndorsementItem
                {
                    ChangeType = EndorsementChangeType.Limit,
                    Action = EndorsementAction.Modify,
                    TargetId = RegistryFixture.CoverageId,
                    Description = "Raised a limit the catalog does not offer",
                },
            ],
            Content = RegistryFixture.Content(999999m),
            Description = "Raised a limit the catalog does not offer",
            CreatedBy = "operator",
        };

        Error error = (await useCase.ExecuteAsync(RegistryFixture.PolicyId, request)).ShouldFail();

        Assert.AreEqual(PolicyRuleCodes.CoverageLimitUnknown, error.Code.Value);
    }

    [TestMethod]
    public async Task ReadOverview_AnswersThePageTheAggregatesAndTheLastEntries()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        InMemoryPolicyRepository journal = repository;
        ReadOverview useCase = new(repository, journal, new TestClock(RegistryFixture.EndorsedAt));

        RegistryOverview overview = (await useCase.ExecuteAsync(PolicyRegistryQuery.All)).ShouldSucceed();

        Assert.HasCount(1, overview.Page.Rows);
        Assert.AreEqual(1, overview.Page.Total);
        Assert.AreEqual(1, overview.Summary.Policies);
        Assert.AreEqual(600.00m, overview.Summary.InForcePremium);
        Assert.AreEqual("EUR", overview.Summary.CurrencyCode);
        Assert.HasCount(1, overview.Summary.Lines);
        Assert.AreEqual("LOB_AUTO", overview.Summary.Lines[0].LobCode);
        Assert.AreEqual(1, overview.Summary.Lines[0].Policies);
        Assert.AreEqual(600.00m, overview.Summary.Lines[0].InForcePremium);
        Assert.HasCount(1, overview.RecentTransactions);
        Assert.AreEqual(new DateOnly(2027, 4, 1), overview.AsOf);
    }
}
