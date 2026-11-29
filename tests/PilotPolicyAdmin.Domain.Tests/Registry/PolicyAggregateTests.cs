using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Registry;

/// <summary>
/// The unit of consistency of phase 2: a version and its transaction written together, a journal that adds
/// up, and a cancellation that ends the cover without deleting the record (docs/phase2-domain.md §3.6, §6–§9).
/// </summary>
/// <remarks>
/// The tests work on the aggregate directly, with the test catalog and the drafts of the domain tests: the
/// arithmetic of the journal and the ordering of the versions are rules of the aggregate, and they hold
/// whether the content came from a wizard, an endorsement or a stored file.
/// </remarks>
[TestClass]
public sealed class PolicyAggregateTests
{
    private static readonly LineDefinition Line = TestLines.Auto();

    private static readonly DateTimeOffset RegisteredAt = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset EndorsedAt = new(2027, 4, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset CancelledAt = new(2027, 7, 1, 9, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void Register_WritesVersionOneAndTheNewBusinessEntryTogether()
    {
        PolicyAggregate aggregate = Registered(600.00m);

        Assert.AreEqual(PolicyStatus.Issued, aggregate.Policy.Status);
        Assert.AreEqual(1, aggregate.Policy.CurrentVersionNumber);
        Assert.HasCount(1, aggregate.Versions);
        Assert.HasCount(1, aggregate.Transactions);

        PolicyVersion version = aggregate.CurrentVersion;
        Assert.AreEqual(1, version.VersionNumber);
        Assert.AreEqual(365, version.TermDays);
        Assert.AreEqual(365, version.PeriodDays);
        Assert.AreEqual(600.00m, version.VersionPremium);
        Assert.AreEqual(version.TransactionId, aggregate.Transactions[0].TransactionId);

        PolicyTransaction newBusiness = aggregate.Transactions[0];
        Assert.AreEqual(PolicyTransactionType.NewBusiness, newBusiness.Type);
        Assert.AreEqual(1, newBusiness.Sequence);
        Assert.AreEqual(1, newBusiness.VersionNumber);
        Assert.AreEqual(600.00m, newBusiness.PremiumChange);
        Assert.AreEqual(600.00m, aggregate.WrittenPremium);
    }

    [TestMethod]
    public void AnEndorsement_WritesTheNextVersionAndOneEntry_WithTheChangeOfTheExample()
    {
        PolicyAggregate registered = Registered(600.00m);
        PolicyContent raised = WithLimitChanged(registered.CurrentVersion.Content, TestDrafts.BodilyInjuryId, 300000m, 600000m);

        PolicyAggregate endorsed = registered
            .Endorse(
                [LimitItem(TestDrafts.BodilyInjuryId, EndorsementAction.Modify)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Raised the bodily injury limit",
                raised,
                Snapshot(720.00m),
                "operator",
                EndorsedAt)
            .ShouldSucceed();

        Assert.AreEqual(2, endorsed.Policy.CurrentVersionNumber);
        Assert.HasCount(2, endorsed.Versions);
        Assert.HasCount(2, endorsed.Transactions);

        PolicyVersion version = endorsed.CurrentVersion;
        Assert.AreEqual(new DateOnly(2027, 4, 1), version.EffectiveDate);
        Assert.AreEqual(275, version.PeriodDays);
        Assert.AreEqual(542.47m, version.VersionPremium);

        PolicyTransaction entry = endorsed.Transactions[1];
        Assert.AreEqual(PolicyTransactionType.Endorsement, entry.Type);
        Assert.AreEqual(90.42m, entry.PremiumChange);
        Assert.IsNotNull(entry.Endorsement);
        Assert.AreEqual(1, entry.Endorsement.Items.Count);
        Assert.AreEqual(690.42m, endorsed.WrittenPremium);
    }

    [TestMethod]
    public void ANamedDriverBatchIsOneEntry()
    {
        PolicyAggregate registered = Registered(600.00m);
        PolicyContent withDriver = WithDriverAdded(registered.CurrentVersion.Content, Guid.NewGuid());

        PolicyAggregate endorsed = registered
            .Endorse(
                [DriverItem(withDriver)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Added a driver",
                withDriver,
                Snapshot(720.00m),
                "operator",
                EndorsedAt)
            .ShouldSucceed();

        Assert.HasCount(2, endorsed.Transactions);
        Assert.HasCount(2, endorsed.Versions);
    }

    [TestMethod]
    public void AnEmptyBatchIsRefused()
    {
        PolicyAggregate registered = Registered(600.00m);

        Error error = registered
            .Endorse(
                [],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Nothing",
                registered.CurrentVersion.Content,
                Snapshot(600.00m),
                "operator",
                EndorsedAt)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.EndorsementEmpty, error.Code.Value);
    }

    [TestMethod]
    public void AnItemThatDoesNotFollowFromTheTwoVersionsIsRefused()
    {
        PolicyAggregate registered = Registered(600.00m);

        // The item adds a coverage that the content already holds: an addition of something present.
        Error error = registered
            .Endorse(
                [CoverageItem(TestDrafts.BodilyInjuryId, EndorsementAction.Add)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Added the coverage that was already there",
                registered.CurrentVersion.Content,
                Snapshot(600.00m),
                "operator",
                EndorsedAt)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.EndorsementItemInvalid, error.Code.Value);
    }

    [TestMethod]
    public void AnEndorsementOutsideTheTermIsRefused()
    {
        PolicyAggregate registered = Registered(600.00m);

        Error error = registered
            .Endorse(
                [LimitItem(TestDrafts.BodilyInjuryId, EndorsementAction.Modify)],
                reason: null,
                reasonText: null,
                "Before the cover starts",
                registered.CurrentVersion.Content,
                Snapshot(600.00m),
                "operator",
                RegisteredAt)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NotInForce, error.Code.Value);
    }

    [TestMethod]
    public void ACancellation_WritesOneEntryAndNoVersion_AndRefundsTheUnearnedPremium()
    {
        PolicyAggregate registered = Registered(600.00m);
        PolicyContent raised = WithLimitChanged(registered.CurrentVersion.Content, TestDrafts.BodilyInjuryId, 300000m, 600000m);
        PolicyAggregate endorsed = registered
            .Endorse(
                [LimitItem(TestDrafts.BodilyInjuryId, EndorsementAction.Modify)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Raised the bodily injury limit",
                raised,
                Snapshot(720.00m),
                "operator",
                EndorsedAt)
            .ShouldSucceed();

        PolicyAggregate cancelled = endorsed
            .Cancel(PolicyChangeReason.InsuredRequest, "The insured sold the vehicle", "Cancelled at the insured's request", "operator", CancelledAt)
            .ShouldSucceed();

        Assert.AreEqual(PolicyStatus.Cancelled, cancelled.Policy.Status);
        Assert.IsNotNull(cancelled.Policy.Cancellation);
        Assert.HasCount(2, cancelled.Versions);
        Assert.HasCount(3, cancelled.Transactions);

        PolicyTransaction entry = cancelled.Transactions[2];
        Assert.AreEqual(PolicyTransactionType.Cancellation, entry.Type);
        Assert.IsNull(entry.VersionNumber);
        Assert.AreEqual(-362.96m, entry.PremiumChange);
        Assert.AreEqual(327.46m, cancelled.WrittenPremium);
        Assert.AreEqual(362.96m, cancelled.RefundedPremium);
        Assert.AreEqual(PolicyReading.Cancelled, cancelled.Read(new DateOnly(2027, 8, 1)));
        Assert.AreEqual(0.00m, cancelled.UnearnedPremium(new DateOnly(2027, 8, 1)));
        Assert.AreEqual(327.46m, cancelled.EarnedPremium(new DateOnly(2027, 8, 1)));
    }

    [TestMethod]
    public void ACancellationOfAThreeVersionChain_ReproducesTheExampleToTheCent_AndReplays()
    {
        // The journal of docs/phase2-domain.md §9.4, whose last entry the cancellation writes: version 3
        // prices 750.00 for 184 days as 378.08, and cancelling at 1 October refunds the 92 days unearned.
        PolicyAggregate registered = Registered(600.00m);
        PolicyContent second = WithLimitChanged(registered.CurrentVersion.Content, TestDrafts.BodilyInjuryId, 300000m, 600000m);
        PolicyAggregate endorsed = registered
            .Endorse(
                [LimitItem(TestDrafts.BodilyInjuryId, EndorsementAction.Modify)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Raised the bodily injury limit",
                second,
                Snapshot(720.00m),
                "operator",
                EndorsedAt)
            .ShouldSucceed();

        DateTimeOffset raisedAgainAt = new(2027, 7, 1, 9, 0, 0, TimeSpan.Zero);
        PolicyContent third = WithLimitChanged(second, TestDrafts.BodilyInjuryId, 500000m, 1000000m);
        PolicyAggregate amended = endorsed
            .Endorse(
                [LimitItem(TestDrafts.BodilyInjuryId, EndorsementAction.Modify)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Raised the bodily injury limit again",
                third,
                Snapshot(750.00m),
                "operator",
                raisedAgainAt)
            .ShouldSucceed();

        DateTimeOffset endedAt = new(2027, 10, 1, 9, 0, 0, TimeSpan.Zero);
        DateOnly endedOn = new(2027, 10, 1);
        PolicyAggregate cancelled = amended
            .Cancel(PolicyChangeReason.InsuredRequest, reasonText: null, "Cancelled at the insured's request", "operator", endedAt)
            .ShouldSucceed();

        Assert.HasCount(3, cancelled.Versions);
        Assert.AreEqual(600.00m, cancelled.Versions[0].VersionPremium);
        Assert.AreEqual(542.47m, cancelled.Versions[1].VersionPremium);
        Assert.AreEqual(378.08m, cancelled.Versions[2].VersionPremium);

        Assert.HasCount(4, cancelled.Transactions);
        Assert.AreEqual(600.00m, cancelled.Transactions[0].PremiumChange);
        Assert.AreEqual(90.42m, cancelled.Transactions[1].PremiumChange);
        Assert.AreEqual(15.12m, cancelled.Transactions[2].PremiumChange);
        Assert.AreEqual(-189.04m, cancelled.Transactions[3].PremiumChange);

        // At the cancellation the written premium is what the cover cost, and nothing is unearned.
        Assert.AreEqual(516.50m, cancelled.WrittenPremium);
        Assert.AreEqual(189.04m, cancelled.RefundedPremium);
        Assert.AreEqual(0.00m, cancelled.UnearnedPremium(endedOn));
        Assert.AreEqual(516.50m, cancelled.EarnedPremium(endedOn));

        // The cancelled policy is still a policy: it replays from its versions and its journal.
        PolicyAggregate restored = PolicyAggregate
            .Rehydrate(cancelled.Policy, cancelled.Versions, cancelled.Transactions)
            .ShouldSucceed();
        Assert.AreEqual(PolicyStatus.Cancelled, restored.Policy.Status);
        Assert.AreEqual(516.50m, restored.WrittenPremium);
        Assert.AreEqual(cancelled.Policy.Cancellation!.EffectiveDate, restored.Policy.Cancellation!.EffectiveDate);
    }

    [TestMethod]
    public void ACancellationDatedBeforeTheLastEntryOfTheJournal_IsRefused()
    {
        PolicyAggregate registered = Registered(600.00m);
        PolicyContent second = WithLimitChanged(registered.CurrentVersion.Content, TestDrafts.BodilyInjuryId, 300000m, 600000m);
        PolicyAggregate endorsed = registered
            .Endorse(
                [LimitItem(TestDrafts.BodilyInjuryId, EndorsementAction.Modify)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Raised the bodily injury limit",
                second,
                Snapshot(720.00m),
                "operator",
                EndorsedAt)
            .ShouldSucceed();

        // The endorsement was processed on 1 April; a cancellation processed on 1 March would be an entry
        // dated before the one it follows, and the journal's dates never go backwards (§8.2).
        Error error = endorsed
            .Cancel(
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Cancelled before the entry it follows",
                "operator",
                EndorsedAt.AddDays(-31))
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.TransactionDateInvalid, error.Code.Value);
        Assert.AreEqual(PolicyStatus.Issued, endorsed.Policy.Status);
        Assert.HasCount(2, endorsed.Transactions);
    }

    [TestMethod]
    public void Rehydrate_RefusesAJournalWhoseDatesGoBackwards()
    {
        PolicyAggregate cancelled = Registered(600.00m)
            .Cancel(PolicyChangeReason.InsuredRequest, reasonText: null, "Cancelled", "operator", CancelledAt)
            .ShouldSucceed();

        PolicyTransaction tampered = cancelled.Transactions[1] with
        {
            TransactionDate = cancelled.Transactions[0].TransactionDate.AddDays(-1),
        };

        Error error = PolicyAggregate
            .Rehydrate(cancelled.Policy, cancelled.Versions, [cancelled.Transactions[0], tampered])
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.TransactionDateInvalid, error.Code.Value);
    }

    [TestMethod]
    public void ACancellationBeforeTheTermStarts_RefundsTheWholePremium()
    {
        PolicyAggregate registered = Registered(600.00m);

        PolicyAggregate cancelled = registered
            .Cancel(
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Cancelled before the cover started",
                "operator",
                RegisteredAt.AddDays(1))
            .ShouldSucceed();

        Assert.AreEqual(new DateOnly(2027, 1, 1), cancelled.Policy.Cancellation!.EffectiveDate);
        Assert.AreEqual(-600.00m, cancelled.Transactions[1].PremiumChange);
        Assert.AreEqual(0.00m, cancelled.WrittenPremium);
    }

    [TestMethod]
    public void ASecondCancellationIsRefused()
    {
        PolicyAggregate cancelled = Registered(600.00m)
            .Cancel(PolicyChangeReason.InsuredRequest, reasonText: null, "Cancelled", "operator", CancelledAt)
            .ShouldSucceed();

        Error error = cancelled
            .Cancel(PolicyChangeReason.Other, "Again", "Cancelled again", "operator", CancelledAt.AddDays(1))
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.CancellationAlreadyCancelled, error.Code.Value);
    }

    [TestMethod]
    public void AnEndorsementOfACancelledPolicyIsRefused()
    {
        PolicyAggregate cancelled = Registered(600.00m)
            .Cancel(PolicyChangeReason.InsuredRequest, reasonText: null, "Cancelled", "operator", CancelledAt)
            .ShouldSucceed();

        Error error = cancelled
            .Endorse(
                [LimitItem(TestDrafts.BodilyInjuryId, EndorsementAction.Modify)],
                reason: null,
                reasonText: null,
                "No change",
                cancelled.CurrentVersion.Content,
                Snapshot(600.00m),
                "operator",
                CancelledAt.AddDays(1))
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NotIssued, error.Code.Value);
    }

    [TestMethod]
    [DataRow(EndorsementChangeType.Coverage)]
    [DataRow(EndorsementChangeType.Driver)]
    public void AnActionTheDocumentDoesNotAllowForItsChangeTypeIsRefused(EndorsementChangeType changeType)
    {
        EndorsementItem item = new()
        {
            ChangeType = changeType,
            Action = EndorsementAction.Modify,
            TargetId = TestDrafts.BodilyInjuryId,
            Description = "Modified a thing the document only adds or removes",
        };

        Error error = Endorsement
            .Create(
                Guid.NewGuid(),
                TestDrafts.PolicyId,
                Guid.NewGuid(),
                new DateOnly(2027, 4, 1),
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                [item],
                EndorsedAt)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.EndorsementItemInvalid, error.Code.Value);
    }

    [TestMethod]
    public void AnEndorsementThatChangesTheNamedInsuredIsRefused()
    {
        PolicyAggregate registered = Registered(600.00m);
        Guid replacementId = Guid.NewGuid();
        PolicyContent swapped = registered.CurrentVersion.Content with
        {
            Parties = [NamedInsured(replacementId, "Ilze Ozola")],
        };

        Error error = registered
            .Endorse(
                [DriverItem(TestDrafts.NamedInsuredId, EndorsementAction.Remove), DriverItem(replacementId, EndorsementAction.Add)],
                PolicyChangeReason.InsuredRequest,
                reasonText: null,
                "Replaced the named insured",
                swapped,
                Snapshot(600.00m),
                "operator",
                EndorsedAt)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.EndorsementFieldForbidden, error.Code.Value);
    }

    [TestMethod]
    public void Rehydrate_RebuildsAStoredPolicy()
    {
        PolicyAggregate registered = Registered(600.00m);

        PolicyAggregate restored = PolicyAggregate
            .Rehydrate(registered.Policy, registered.Versions, registered.Transactions)
            .ShouldSucceed();

        Assert.AreEqual(600.00m, restored.WrittenPremium);
        Assert.AreEqual(registered.CurrentVersion.VersionId, restored.CurrentVersion.VersionId);
    }

    [TestMethod]
    public void Rehydrate_RefusesAJournalAmountItsVersionsDoNotExplain()
    {
        PolicyAggregate registered = Registered(600.00m);
        PolicyTransaction tampered = registered.Transactions[0] with { PremiumChange = 599.99m };

        Error error = PolicyAggregate
            .Rehydrate(registered.Policy, registered.Versions, [tampered])
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.TransactionPremiumMismatch, error.Code.Value);
    }

    [TestMethod]
    public void Rehydrate_RefusesAVersionWithoutItsTransaction()
    {
        PolicyAggregate registered = Registered(600.00m);
        PolicyVersion orphan = registered.CurrentVersion with { VersionNumber = 2 };

        Error error = PolicyAggregate
            .Rehydrate(registered.Policy with { CurrentVersionNumber = 2 }, [registered.CurrentVersion, orphan], registered.Transactions)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.TransactionOrphan, error.Code.Value);
    }

    [TestMethod]
    public void ReadsTheTermAsThePolicyDoes()
    {
        PolicyAggregate registered = Registered(600.00m);

        Assert.AreEqual(PolicyReading.NotYetEffective, registered.Read(new DateOnly(2026, 12, 25)));
        Assert.AreEqual(PolicyReading.InForce, registered.Read(new DateOnly(2027, 4, 1)));
        Assert.AreEqual(PolicyReading.TermEnded, registered.Read(new DateOnly(2028, 2, 1)));
        Assert.AreEqual(0.00m, registered.InForcePremium(new DateOnly(2026, 12, 25)));
        Assert.AreEqual(600.00m, registered.InForcePremium(new DateOnly(2027, 4, 1)));
    }

    /// <summary>A policy of the test line, registered with the premium of its snapshot.</summary>
    private static PolicyAggregate Registered(decimal total)
    {
        Policy draft = TestDrafts.Bound(Line);
        draft.Issue(TestDrafts.BindMoment.AddHours(1)).ShouldSucceed();

        return PolicyAggregate
            .Register(
                draft,
                PolicyContent.FromDraft(draft),
                Snapshot(total),
                "New business",
                "operator",
                RegisteredAt)
            .ShouldSucceed();
    }

    /// <summary>A rating snapshot of the test line, of the given total.</summary>
    private static PremiumSnapshot Snapshot(decimal total) => new(
        Guid.NewGuid(),
        "test",
        Rows: [],
        Adjustments: [],
        Net: total,
        Fees: 0m,
        TaxRate: 0m,
        Tax: 0m,
        Total: total,
        MinimumPremiumApplied: false);

    /// <summary>The content with the limits of one coverage replaced.</summary>
    private static PolicyContent WithLimitChanged(PolicyContent content, Guid coverageId, decimal perPerson, decimal perAccident) =>
        content with
        {
            Coverages = [.. content.Coverages.Select(coverage => coverage.CoverageId == coverageId
                ? coverage with
                {
                    Limits = [new Limit(LimitScope.PerPerson, perPerson), new Limit(LimitScope.PerAccident, perAccident)],
                }
                : coverage)],
        };

    /// <summary>The content with a driver added, as one batch of one item.</summary>
    private static PolicyContent WithDriverAdded(PolicyContent content, Guid driverId) =>
        content with
        {
            Parties =
            [
                .. content.Parties,
                new Party
                {
                    PartyId = driverId,
                    Type = PartyType.Individual,
                    Roles = PartyRoles.Driver,
                    FullName = "Jānis Bērziņš",
                    Identifier = "201185-12345",
                    DateOfBirth = new DateOnly(2011, 8, 5),
                    LicenseSince = new DateOnly(2029, 8, 5),
                    Address = new Address("LV", "Riga", "Brīvības 1", "LV-1010"),
                },
            ],
        };

    private static EndorsementItem LimitItem(Guid coverageId, EndorsementAction action) => new()
    {
        ChangeType = EndorsementChangeType.Limit,
        Action = action,
        TargetId = coverageId,
        Description = "Changed a limit",
    };

    private static EndorsementItem CoverageItem(Guid coverageId, EndorsementAction action) => new()
    {
        ChangeType = EndorsementChangeType.Coverage,
        Action = action,
        TargetId = coverageId,
        Description = "Changed a coverage",
    };

    /// <summary>A complete named insured who is also the driver, for a content that swaps the party.</summary>
    private static Party NamedInsured(Guid partyId, string fullName) => new()
    {
        PartyId = partyId,
        Type = PartyType.Individual,
        Roles = PartyRoles.NamedInsured | PartyRoles.Driver,
        FullName = fullName,
        Identifier = "220290-12345",
        DateOfBirth = new DateOnly(1990, 2, 22),
        LicenseSince = new DateOnly(2009, 3, 2),
        Address = new Address("LV", "Riga", "Brīvības 1", "LV-1010"),
    };

    private static EndorsementItem DriverItem(PolicyContent content) =>
        DriverItem(content.Parties[^1].PartyId, EndorsementAction.Add);

    private static EndorsementItem DriverItem(Guid partyId, EndorsementAction action) => new()
    {
        ChangeType = EndorsementChangeType.Driver,
        Action = action,
        TargetId = partyId,
        Description = "Changed a driver",
    };
}
