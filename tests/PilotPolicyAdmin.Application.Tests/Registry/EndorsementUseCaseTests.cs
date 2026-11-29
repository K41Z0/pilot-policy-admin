using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Tests.Registry;

/// <summary>
/// The endorsement use case: every kind of change re-rates the whole resulting version, writes it as the
/// next version with its transaction, and leaves the version it replaces untouched (docs/phase2-domain.md
/// §7, §9).
/// </summary>
/// <remarks>
/// The rating service is a fake that answers the total the test sets; the content and the item list are the
/// document's own types. What these tests prove is the order of work of the use case — validate the
/// version, price all of it, write the pair — and the arithmetic of the journal against the days of the
/// term. The policy of the fixture is effective 2027-01-01 and expires 2028-01-01, so an endorsement
/// applied on 2027-04-01 prices 275 of its 365 days.
/// </remarks>
[TestClass]
public sealed class EndorsementUseCaseTests
{
    private const decimal InitialTotal = 600.00m;

    private static readonly decimal[] VersionPremiums = [600.00m, 542.47m, 378.08m];

    private static readonly decimal[] JournalChanges = [600.00m, 90.42m, 15.12m];

    [TestMethod]
    public async Task AnEndorsedLimit_WritesVersionTwo_ReRatesTheWholeVersion_AndKeepsVersionOne()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, ApplyEndorsement endorsement, FakeRatingService rating) =
            RegistryWith(original, InitialTotal, ratedAt: 720.00m);
        PolicyContent raised = WithLimit(original, 200000m);

        OpenedPolicy opened = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.Limit, EndorsementAction.Modify, RegistryFixture.CoverageId, "Raised property damage to 200 000")], raised)))
            .ShouldSucceed();

        Assert.AreEqual(2, opened.CurrentVersion.VersionNumber);
        Assert.AreEqual(new DateOnly(2027, 4, 1), opened.CurrentVersion.EffectiveDate);
        Assert.AreEqual(275, opened.CurrentVersion.PeriodDays);
        Assert.AreEqual(542.47m, opened.CurrentVersion.VersionPremium);
        Assert.AreEqual(90.42m, opened.Aggregate.Transactions[1].PremiumChange);
        Assert.AreEqual(690.42m, opened.WrittenPremium);

        PolicyTransaction entry = opened.Aggregate.Transactions[1];
        Assert.AreEqual(PolicyTransactionType.Endorsement, entry.Type);
        Assert.AreEqual(2, entry.VersionNumber);
        Assert.IsNotNull(entry.Endorsement);
        Assert.HasCount(1, entry.Endorsement.Items);

        // The whole resulting version was priced: the engine saw the raised limit, not the delta.
        Assert.AreEqual(200000m, rating.LastRequest!.Coverages.Single().Limits[0].Amount);

        PolicyAggregate stored = repository.Policies.Single();
        Assert.HasCount(2, stored.Versions);
        Assert.HasCount(2, stored.Transactions);

        PolicyVersion first = stored.Versions[0];
        Assert.AreEqual(1, first.VersionNumber);
        Assert.AreEqual(new DateOnly(2027, 1, 1), first.EffectiveDate);
        Assert.AreEqual(InitialTotal, first.VersionPremium);
        Assert.AreEqual(100000m, first.Content.Coverages.Single().Limits[0].Amount);
        Assert.AreEqual(PolicyTransactionType.NewBusiness, stored.Transactions[0].Type);
        Assert.AreEqual(InitialTotal, stored.Transactions[0].PremiumChange);
    }

    [TestMethod]
    public async Task TwoDriversAddedInOneBatch_AreOneVersionAndOneTransaction()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, ApplyEndorsement endorsement, _) =
            RegistryWith(original, InitialTotal, ratedAt: 720.00m);
        Guid secondDriver = Guid.NewGuid();
        PolicyContent withDrivers = WithDriver(WithDriver(original, RegistryFixture.SecondDriverId), secondDriver);

        OpenedPolicy opened = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request(
                [
                    Item(EndorsementChangeType.Driver, EndorsementAction.Add, RegistryFixture.SecondDriverId, "Added a named driver"),
                    Item(EndorsementChangeType.Driver, EndorsementAction.Add, secondDriver, "Added a second named driver"),
                ],
                withDrivers)))
            .ShouldSucceed();

        Assert.HasCount(3, opened.CurrentVersion.Content.Parties);
        Assert.HasCount(2, opened.Aggregate.Transactions);
        Assert.HasCount(2, opened.Aggregate.Transactions[1].Endorsement!.Items);
        Assert.HasCount(2, repository.Policies.Single().Versions);
        Assert.AreEqual(90.42m, opened.Aggregate.Transactions[1].PremiumChange);
    }

    [TestMethod]
    public async Task ACoverageAdded_ReRatesTheVersionWithTheNewCoverage()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, ApplyEndorsement endorsement, FakeRatingService rating) =
            RegistryWith(original, InitialTotal, ratedAt: 650.00m);
        PolicyContent withTowing = WithTowing(original);

        OpenedPolicy opened = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.Coverage, EndorsementAction.Add, RegistryFixture.TowingCoverageId, "Added towing and assistance")], withTowing)))
            .ShouldSucceed();

        Assert.HasCount(2, opened.CurrentVersion.Content.Coverages);
        Assert.HasCount(2, rating.LastRequest!.Coverages);
        Assert.AreEqual(489.73m, opened.CurrentVersion.VersionPremium);
        Assert.AreEqual(37.68m, opened.Aggregate.Transactions[1].PremiumChange);
        Assert.HasCount(1, repository.Policies.Single().Versions[0].Content.Coverages);
    }

    [TestMethod]
    public async Task ACoverageRemoved_ReRatesTheVersionWithoutIt()
    {
        PolicyContent withTowing = WithTowing(RegistryFixture.Content());
        (InMemoryPolicyRepository repository, ApplyEndorsement endorsement, FakeRatingService rating) =
            RegistryWith(withTowing, total: 650.00m, ratedAt: InitialTotal);
        PolicyContent withoutTowing = WithoutCoverage(withTowing, RegistryFixture.TowingCoverageId);

        OpenedPolicy opened = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.Coverage, EndorsementAction.Remove, RegistryFixture.TowingCoverageId, "Removed towing and assistance")], withoutTowing)))
            .ShouldSucceed();

        Assert.HasCount(1, opened.CurrentVersion.Content.Coverages);
        Assert.HasCount(1, rating.LastRequest!.Coverages);
        Assert.AreEqual(452.05m, opened.CurrentVersion.VersionPremium);
        Assert.AreEqual(-37.68m, opened.Aggregate.Transactions[1].PremiumChange);
        Assert.HasCount(2, repository.Policies.Single().Versions[0].Content.Coverages);
    }

    [TestMethod]
    public async Task ADeductibleChanged_WritesTheNextVersionAndItsChange()
    {
        PolicyContent withDeductible = WithDeductible(RegistryFixture.Content(), 500m);
        (_, ApplyEndorsement endorsement, _) = RegistryWith(withDeductible, total: 650.00m, ratedAt: InitialTotal);
        PolicyContent lowered = WithDeductible(withDeductible, 250m);

        OpenedPolicy opened = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.Deductible, EndorsementAction.Modify, RegistryFixture.CoverageId, "Lowered the deductible to 250")], lowered)))
            .ShouldSucceed();

        Coverage coverage = opened.CurrentVersion.Content.Coverages.Single();
        Assert.AreEqual(250m, coverage.Deductibles.Single().Amount);
        Assert.AreEqual(500m, opened.Aggregate.Versions[0].Content.Coverages.Single().Deductibles.Single().Amount);
        Assert.AreEqual(-37.68m, opened.Aggregate.Transactions[1].PremiumChange);
    }

    [TestMethod]
    public async Task ADriverRemoved_KeepsTheNamedDriverAndWritesTheNextVersion()
    {
        PolicyContent withDriver = WithDriver(RegistryFixture.Content(), RegistryFixture.SecondDriverId);
        (_, ApplyEndorsement endorsement, _) = RegistryWith(withDriver, total: 720.00m, ratedAt: InitialTotal);
        PolicyContent withoutDriver = WithoutParty(withDriver, RegistryFixture.SecondDriverId);

        OpenedPolicy opened = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.Driver, EndorsementAction.Remove, RegistryFixture.SecondDriverId, "Removed a named driver")], withoutDriver)))
            .ShouldSucceed();

        Assert.HasCount(1, opened.CurrentVersion.Content.Parties);
        Assert.HasCount(2, opened.Aggregate.Versions[0].Content.Parties);
        Assert.AreEqual(452.05m, opened.CurrentVersion.VersionPremium);
        Assert.AreEqual(-90.42m, opened.Aggregate.Transactions[1].PremiumChange);
    }

    [TestMethod]
    public async Task AnInsuredObjectChanged_WritesTheNextVersionWithTheNewDetails()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, ApplyEndorsement endorsement, FakeRatingService rating) =
            RegistryWith(original, InitialTotal, ratedAt: 640.00m);
        PolicyContent withPlate = WithVehiclePlate(original, "LV-1234");

        OpenedPolicy opened = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.InsuredObject, EndorsementAction.Modify, RegistryFixture.VehicleId, "Recorded the registration plate")], withPlate)))
            .ShouldSucceed();

        Vehicle current = Assert.IsInstanceOfType<Vehicle>(opened.CurrentVersion.Content.Objects.Single());
        Vehicle first = Assert.IsInstanceOfType<Vehicle>(repository.Policies.Single().Versions[0].Content.Objects.Single());
        Assert.AreEqual("LV-1234", current.Plate);
        Assert.IsNull(first.Plate);
        Assert.AreEqual(482.19m, opened.CurrentVersion.VersionPremium);
        Assert.AreEqual(30.14m, opened.Aggregate.Transactions[1].PremiumChange);
        Assert.AreEqual("LV-1234", Assert.IsInstanceOfType<Vehicle>(rating.LastRequest!.Objects.Single()).Plate);
    }

    [TestMethod]
    public async Task RemovingTheLastDriver_IsRefused_AndNothingIsWritten()
    {
        PolicyContent namedInsuredOnly = RegistryFixture.Content() with
        {
            Parties = [RegistryFixture.Content().Parties[0] with { Roles = PartyRoles.NamedInsured }],
        };
        PolicyContent withDriver = WithDriver(namedInsuredOnly, RegistryFixture.SecondDriverId);
        (InMemoryPolicyRepository repository, ApplyEndorsement endorsement, _) =
            RegistryWith(withDriver, InitialTotal, ratedAt: InitialTotal);
        PolicyContent withoutDriver = WithoutParty(withDriver, RegistryFixture.SecondDriverId);

        Error error = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.Driver, EndorsementAction.Remove, RegistryFixture.SecondDriverId, "Removed the only driver")], withoutDriver)))
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.DriverLastRemoved, error.Code.Value);
        PolicyAggregate stored = repository.Policies.Single();
        Assert.HasCount(1, stored.Versions);
        Assert.HasCount(1, stored.Transactions);
        Assert.AreEqual(InitialTotal, stored.WrittenPremium);
    }

    [TestMethod]
    public async Task TwoEndorsements_WriteTheChainOfVersionsAndTheJournalOfTheExample()
    {
        (InMemoryPolicyRepository repository, ApplyEndorsement first, _) =
            RegistryWith(RegistryFixture.Content(), InitialTotal, ratedAt: 720.00m);
        LineDefinition line = RegistryFixture.Line();

        OpenedPolicy afterFirst = (await first.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.Limit, EndorsementAction.Modify, RegistryFixture.CoverageId, "Raised property damage to 200 000")], WithLimit(RegistryFixture.Content(), 200000m))))
            .ShouldSucceed();

        PolicyContent raised = afterFirst.CurrentVersion.Content;
        ApplyEndorsement second = new(
            repository,
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(750.00m)),
            new TestClock(new DateTimeOffset(2027, 7, 1, 9, 0, 0, TimeSpan.Zero)));

        OpenedPolicy afterSecond = (await second.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([Item(EndorsementChangeType.InsuredObject, EndorsementAction.Modify, RegistryFixture.VehicleId, "Recorded the registration plate")], WithVehiclePlate(raised, "LV-5678"))))
            .ShouldSucceed();

        PolicyAggregate stored = repository.Policies.Single();
        Assert.HasCount(3, stored.Versions);
        Assert.HasCount(3, stored.Transactions);
        CollectionAssert.AreEqual(
            VersionPremiums,
            stored.Versions.Select(version => version.VersionPremium).ToArray());
        CollectionAssert.AreEqual(
            JournalChanges,
            stored.Transactions.Select(entry => entry.PremiumChange).ToArray());
        Assert.AreEqual(705.54m, afterSecond.WrittenPremium);
        Assert.AreEqual(1, stored.Versions[0].VersionNumber);
        Assert.AreEqual(100000m, stored.Versions[0].Content.Coverages.Single().Limits[0].Amount);
    }

    /// <summary>A registry with one issued policy, its endorsement use case and the fake that prices it.</summary>
    private static (InMemoryPolicyRepository Repository, ApplyEndorsement Endorsement, FakeRatingService Rating) RegistryWith(
        PolicyContent content,
        decimal total,
        decimal ratedAt)
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(line, content, total));
        FakeRatingService rating = new(RegistryFixture.Snapshot(ratedAt));
        ApplyEndorsement useCase = new(
            repository,
            new FakeLineCatalog(line),
            rating,
            new TestClock(RegistryFixture.EndorsedAt));
        return (repository, useCase, rating);
    }

    private static EndorsementRequest Request(IReadOnlyList<EndorsementItem> items, PolicyContent content) => new()
    {
        Items = items,
        Content = content,
        Reason = PolicyChangeReason.InsuredRequest,
        Description = "Changed the policy at the insured's request",
        CreatedBy = "operator",
    };

    private static EndorsementItem Item(
        EndorsementChangeType changeType,
        EndorsementAction action,
        Guid targetId,
        string description) => new()
    {
        ChangeType = changeType,
        Action = action,
        TargetId = targetId,
        Description = description,
    };

    private static PolicyContent WithLimit(PolicyContent content, decimal amount) => content with
    {
        Coverages =
        [
            .. content.Coverages.Select(coverage => coverage.CoverageId == RegistryFixture.CoverageId
                ? coverage with { Limits = [new Limit(LimitScope.PerAccident, amount)] }
                : coverage),
        ],
    };

    private static PolicyContent WithDeductible(PolicyContent content, decimal amount) => content with
    {
        Coverages =
        [
            .. content.Coverages.Select(coverage => coverage.CoverageId == RegistryFixture.CoverageId
                ? coverage with { Deductibles = [new Deductible(DeductibleType.Fixed, amount, DeductibleBasis.PerClaim)] }
                : coverage),
        ],
    };

    private static PolicyContent WithTowing(PolicyContent content) => content with
    {
        Coverages =
        [
            .. content.Coverages,
            new Coverage
            {
                CoverageId = RegistryFixture.TowingCoverageId,
                Code = RegistryFixture.TowingCode,
                Category = CoverageCategory.Assistance,
                Scope = CoverageScope.PerObject,
                ObjectId = RegistryFixture.VehicleId,
                Status = CoverageStatus.Active,
                Limits = [new Limit(LimitScope.PerAccident, 100m)],
            },
        ],
    };

    private static PolicyContent WithoutCoverage(PolicyContent content, Guid coverageId) => content with
    {
        Coverages = [.. content.Coverages.Where(coverage => coverage.CoverageId != coverageId)],
    };

    private static PolicyContent WithDriver(PolicyContent content, Guid partyId) => content with
    {
        Parties =
        [
            .. content.Parties,
            new Party
            {
                PartyId = partyId,
                Type = PartyType.Individual,
                Roles = PartyRoles.Driver,
                FullName = "Jānis Bērziņš",
                Identifier = "201185-12345",
                DateOfBirth = new DateOnly(1985, 11, 20),
                LicenseSince = new DateOnly(2005, 8, 5),
                Address = new Address("LV", "Riga", "Brīvības 1", "LV-1010"),
            },
        ],
    };

    private static PolicyContent WithoutParty(PolicyContent content, Guid partyId) => content with
    {
        Parties = [.. content.Parties.Where(party => party.PartyId != partyId)],
    };

    private static PolicyContent WithVehiclePlate(PolicyContent content, string plate) => content with
    {
        Objects = [.. content.Objects.Select(insuredObject => insuredObject is Vehicle vehicle
            ? vehicle with { Plate = plate }
            : insuredObject)],
    };
}
