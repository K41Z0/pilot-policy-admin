using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Tests.Registry;

/// <summary>
/// The preview of an endorsement: the version a change would write and the amount it would move, without the
/// write (ARCHITECTURE.md §10.3).
/// </summary>
/// <remarks>
/// The point of the use case is that the number a wizard shows is the number the policy is written with, so
/// these tests compare the preview with the endorsement it precedes rather than with arithmetic of their own:
/// the same request, evaluated twice, once read and once saved.
/// </remarks>
[TestClass]
public sealed class EndorsementPreviewTests
{
    private const decimal InitialTotal = 600.00m;

    [TestMethod]
    public async Task ThePreview_AnswersTheNextVersionAndItsAmounts_AndWritesNothing()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, PreviewEndorsement preview, _) =
            RegistryWith(original, InitialTotal, ratedAt: 720.00m);

        EndorsementPreview change = (await preview.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request([LimitItem()], WithLimit(original, 200000m))))
            .ShouldSucceed();

        Assert.AreEqual(RegistryFixture.PolicyId, change.PolicyId);
        Assert.AreEqual("EUR", change.CurrencyCode);
        Assert.AreEqual(1, change.CurrentVersionNumber);
        Assert.AreEqual(2, change.NextVersionNumber);
        Assert.AreEqual(new DateOnly(2027, 4, 1), change.EffectiveDate);
        Assert.AreEqual(600.00m, change.CurrentVersionPremium);
        Assert.AreEqual(542.47m, change.NextVersionPremium);
        Assert.AreEqual(720.00m, change.FullTermPremium);
        Assert.AreEqual(90.42m, change.PremiumChange);
        Assert.AreEqual(690.42m, change.WrittenPremiumAfter);

        // A preview is a reading: the registry the policy is stored in did not gain a version or an entry.
        PolicyAggregate stored = repository.Policies.Single();
        Assert.HasCount(1, stored.Versions);
        Assert.HasCount(1, stored.Transactions);
        Assert.AreEqual(1, stored.Policy.CurrentVersionNumber);
    }

    [TestMethod]
    public async Task ThePreview_AndTheEndorsementItPrecedes_AgreeToTheCent()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, PreviewEndorsement preview, FakeRatingService rating) =
            RegistryWith(original, InitialTotal, ratedAt: 720.00m);
        Guid secondDriver = Guid.NewGuid();
        IReadOnlyList<EndorsementItem> items =
        [
            Item(EndorsementChangeType.Driver, EndorsementAction.Add, secondDriver, "Driver Jānis Bērziņš added"),
        ];
        PolicyContent withDriver = WithDriver(original, secondDriver);

        EndorsementPreview change = (await preview.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request(items, withDriver)))
            .ShouldSucceed();

        ApplyEndorsement endorsement = new(
            repository,
            new FakeLineCatalog(RegistryFixture.Line()),
            rating,
            new TestClock(RegistryFixture.EndorsedAt));

        OpenedPolicy applied = (await endorsement.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request(items, withDriver)))
            .ShouldSucceed();

        Assert.AreEqual(change.NextVersionNumber, applied.CurrentVersion.VersionNumber);
        Assert.AreEqual(change.EffectiveDate, applied.CurrentVersion.EffectiveDate);
        Assert.AreEqual(change.NextVersionPremium, applied.CurrentVersion.VersionPremium);
        Assert.AreEqual(change.FullTermPremium, applied.CurrentVersion.FullTermPremium.Total);
        Assert.AreEqual(change.PremiumChange, applied.Aggregate.Transactions[^1].PremiumChange);
        Assert.AreEqual(change.WrittenPremiumAfter, applied.WrittenPremium);
    }

    [TestMethod]
    public async Task ThePreview_RefusesAChangeTheEndorsementWouldRefuse_AndNothingIsWritten()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, PreviewEndorsement preview, _) =
            RegistryWith(original, InitialTotal, ratedAt: 720.00m);

        // A coverage is added or removed by an endorsement; modifying one is not a change the document allows
        // for it (docs/phase2-domain.md §7.1).
        Error refused = (await preview.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request(
                [Item(EndorsementChangeType.Coverage, EndorsementAction.Modify, RegistryFixture.CoverageId, "Changed a coverage")],
                WithLimit(original, 200000m))))
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.EndorsementItemInvalid, refused.Code.Value);
        Assert.HasCount(1, repository.Policies.Single().Versions);
    }

    [TestMethod]
    public async Task ThePreview_RefusesAVersionThatBreaksAPhaseOneRule()
    {
        PolicyContent original = RegistryFixture.Content();
        (InMemoryPolicyRepository repository, PreviewEndorsement preview, _) =
            RegistryWith(original, InitialTotal, ratedAt: 720.00m);

        // Taking the only coverage out leaves a version that is not a policy: the phase-1 rules refuse it, and
        // the finding carries the code of the phase-1 rule the user interface already translates.
        Error refused = (await preview.ExecuteAsync(
            RegistryFixture.PolicyId,
            Request(
                [Item(EndorsementChangeType.Coverage, EndorsementAction.Remove, RegistryFixture.CoverageId, "Removed the coverage")],
                original with { Coverages = [] })))
            .ShouldFail();

        Assert.AreEqual(PolicyRuleCodes.CoverageMissing, refused.Code.Value);
        Assert.HasCount(1, repository.Policies.Single().Versions);
    }

    [TestMethod]
    public async Task ThePreview_OfAPolicyTheRegistryDoesNotHold_IsReported()
    {
        PolicyContent original = RegistryFixture.Content();
        (_, PreviewEndorsement preview, _) = RegistryWith(original, InitialTotal, ratedAt: 720.00m);

        Error missing = (await preview.ExecuteAsync(
            Guid.NewGuid(),
            Request([LimitItem()], WithLimit(original, 200000m))))
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NotFound, missing.Code.Value);
    }

    /// <summary>A registry with one issued policy, its preview use case and the fake that prices it.</summary>
    private static (InMemoryPolicyRepository Repository, PreviewEndorsement Preview, FakeRatingService Rating) RegistryWith(
        PolicyContent content,
        decimal total,
        decimal ratedAt)
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(line, content, total));
        FakeRatingService rating = new(RegistryFixture.Snapshot(ratedAt));
        PreviewEndorsement preview = new(
            repository,
            new FakeLineCatalog(line),
            rating,
            new TestClock(RegistryFixture.EndorsedAt));
        return (repository, preview, rating);
    }

    private static EndorsementItem LimitItem() =>
        Item(EndorsementChangeType.Limit, EndorsementAction.Modify, RegistryFixture.CoverageId,
            "Limit of AUTO_LIAB_PD changed");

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
}
