using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Tests.Registry;

/// <summary>
/// Cancelling a policy through its use case: the cover ends, the record stays, and the journal gains one
/// entry that is the policy's last (docs/phase2-domain.md §4.2, §8.2, §10.5).
/// </summary>
/// <remarks>
/// The cancellation is the only transition after issue, so it is proven where a person performs it — at the
/// use case, over the ports — and after every operation the registry itself is read back: a refusal writes
/// nothing, and a completed cancellation is visible in the list, the aggregates and the journal.
/// </remarks>
[TestClass]
public sealed class CancellationUseCaseTests
{
    [TestMethod]
    public async Task ACancellation_WritesItsEntryAndLeavesThePolicyInTheRegistry()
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

        // The record: the status is terminal, the cancellation is recorded, and no version was written.
        Assert.AreEqual(PolicyStatus.Cancelled, cancelled.Aggregate.Policy.Status);
        Assert.AreEqual(PolicyReading.Cancelled, cancelled.Reading);
        Assert.HasCount(1, cancelled.Aggregate.Versions);
        Assert.IsNotNull(cancelled.Aggregate.Policy.Cancellation);
        Assert.AreEqual(PolicyChangeReason.InsuredRequest, cancelled.Aggregate.Policy.Cancellation!.Reason);
        Assert.AreEqual(new DateOnly(2027, 7, 1), cancelled.Aggregate.Policy.Cancellation.EffectiveDate);
        Assert.AreEqual(RegistryFixture.CancelledAt, cancelled.Aggregate.Policy.Cancellation.CancelledAt);

        // The journal: one more entry, last, of the cancellation type, carrying its reason and its refund.
        PolicyTransaction entry = cancelled.Aggregate.Transactions[^1];
        Assert.HasCount(2, cancelled.Aggregate.Transactions);
        Assert.AreEqual(2, entry.Sequence);
        Assert.AreEqual(PolicyTransactionType.Cancellation, entry.Type);
        Assert.IsNull(entry.VersionNumber);
        Assert.IsNotNull(entry.Cancellation);
        Assert.AreEqual(-302.47m, entry.PremiumChange);
        Assert.AreEqual("Cancelled at the insured's request", entry.Description);

        // The money: the premium written stays, the unearned part is gone, and the refund is that part.
        Assert.AreEqual(297.53m, cancelled.WrittenPremium);
        Assert.AreEqual(302.47m, cancelled.Aggregate.RefundedPremium);
        Assert.AreEqual(0m, cancelled.InForcePremium);
        Assert.AreEqual(0m, cancelled.UnearnedPremium);
        Assert.AreEqual(297.53m, cancelled.EarnedPremium);
    }

    [TestMethod]
    public async Task ACancelledPolicy_IsStillListed_AndCountedAsCancelled()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        CancelPolicy useCase = new(repository, new TestClock(RegistryFixture.CancelledAt));

        await useCase.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            "operator");

        DateOnly today = DateOnly.FromDateTime(RegistryFixture.CancelledAt.UtcDateTime);
        PolicyRegistryPage page = (await repository.ListAsync(PolicyRegistryQuery.All, today)).ShouldSucceed();
        PolicyRegistryPage cancelledOnly = (await repository.ListAsync(
            new PolicyRegistryQuery { Status = PolicyStatus.Cancelled },
            today)).ShouldSucceed();
        PolicyRegistrySummary summary = (await repository.SummarizeAsync(PolicyRegistryQuery.All, today)).ShouldSucceed();

        // Nothing was deleted: the registry holds the policy, the status filter finds it, and the row says so.
        Assert.AreEqual(1, page.Total);
        Assert.HasCount(1, page.Rows);
        PolicyRegistryRow row = page.Rows[0];
        Assert.AreEqual(PolicyStatus.Cancelled, row.Status);
        Assert.AreEqual(PolicyReading.Cancelled, row.Reading);
        Assert.AreEqual(new DateOnly(2027, 7, 1), row.CancellationEffectiveDate);
        Assert.AreEqual(0m, row.InForcePremium);
        Assert.AreEqual(297.53m, row.WrittenPremium);
        Assert.AreEqual(302.47m, row.RefundedPremium);

        Assert.AreEqual(1, cancelledOnly.Total);
        Assert.AreEqual(RegistryFixture.PolicyNumber, cancelledOnly.Rows[0].PolicyNumber);

        Assert.AreEqual(1, summary.Policies);
        Assert.AreEqual(1, summary.StatusCounts[PolicyStatus.Cancelled]);
        Assert.AreEqual(0, summary.StatusCounts.GetValueOrDefault(PolicyStatus.Issued));
        Assert.AreEqual(0m, summary.InForcePremium);
        Assert.AreEqual(302.47m, summary.RefundedPremium);
        Assert.AreEqual(1, summary.Cancellations);
    }

    [TestMethod]
    public async Task ASecondCancellation_IsRefused_AndWritesNothing()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        CancelPolicy useCase = new(repository, new TestClock(RegistryFixture.CancelledAt));

        (await useCase.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            "operator")).ShouldSucceed();

        Error error = (await useCase.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.Other,
            "The insured changed their mind",
            "Cancelled again",
            "operator")).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.CancellationAlreadyCancelled, error.Code.Value);

        PolicyAggregate stored = repository.Policies.Single();
        Assert.HasCount(2, stored.Transactions);
        Assert.HasCount(1, stored.Versions);
        Assert.AreEqual(PolicyStatus.Cancelled, stored.Policy.Status);
        Assert.AreEqual(new DateOnly(2027, 7, 1), stored.Transactions[^1].TransactionDate);
    }

    [TestMethod]
    public async Task AnEndorsementOfACancelledPolicy_IsRefused_AndWritesNothing()
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        CancelPolicy cancel = new(repository, new TestClock(RegistryFixture.CancelledAt));
        ApplyEndorsement endorse = new(
            repository,
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(720.00m)),
            new TestClock(RegistryFixture.CancelledAt.AddDays(1)));

        (await cancel.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            "operator")).ShouldSucceed();

        EndorsementRequest request = new()
        {
            Items =
            [
                new EndorsementItem
                {
                    ChangeType = EndorsementChangeType.Limit,
                    Action = EndorsementAction.Modify,
                    TargetId = RegistryFixture.CoverageId,
                    Description = "Raised property damage liability",
                },
            ],
            Content = RegistryFixture.Content(200000m),
            Reason = PolicyChangeReason.InsuredRequest,
            Description = "Raised property damage liability",
            CreatedBy = "operator",
        };

        Error error = (await endorse.ExecuteAsync(RegistryFixture.PolicyId, request)).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NotIssued, error.Code.Value);

        PolicyAggregate stored = repository.Policies.Single();
        Assert.AreEqual(PolicyStatus.Cancelled, stored.Policy.Status);
        Assert.HasCount(1, stored.Versions);
        Assert.HasCount(2, stored.Transactions);
    }

    [TestMethod]
    public async Task ACancellationOfATermThatHasEnded_IsRefused_AndWritesNothing()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        CancelPolicy useCase = new(
            repository,
            new TestClock(RegistryFixture.ExpirationDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)));

        Error error = (await useCase.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled after the term ended",
            "operator")).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.NotInForce, error.Code.Value);

        PolicyAggregate stored = repository.Policies.Single();
        Assert.AreEqual(PolicyStatus.Issued, stored.Policy.Status);
        Assert.IsNull(stored.Policy.Cancellation);
        Assert.HasCount(1, stored.Transactions);
    }

    [TestMethod]
    public async Task ACancellationBeforeTheCoverStarts_TakesEffectAtInception_AndRefundsEverything()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));

        // A policy issued on 15 December for a term that starts on 1 January: the cancellation is processed
        // before the cover starts, so it is a flat one (docs/phase2-domain.md §8.2).
        DateTimeOffset processed = RegistryFixture.IssuedAt.AddDays(5);
        CancelPolicy useCase = new(repository, new TestClock(processed));

        OpenedPolicy cancelled = (await useCase.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled before the cover started",
            "operator")).ShouldSucceed();

        Assert.AreEqual(PolicyStatus.Cancelled, cancelled.Aggregate.Policy.Status);
        Assert.AreEqual(RegistryFixture.EffectiveDate, cancelled.Aggregate.Policy.Cancellation!.EffectiveDate);
        Assert.AreEqual(processed, cancelled.Aggregate.Policy.Cancellation.CancelledAt);
        Assert.AreEqual(-600.00m, cancelled.Aggregate.Transactions[^1].PremiumChange);
        Assert.AreEqual(0m, cancelled.WrittenPremium);
        Assert.AreEqual(600.00m, cancelled.Aggregate.RefundedPremium);
        Assert.AreEqual(0m, cancelled.InForcePremium);
        Assert.AreEqual(0m, cancelled.EarnedPremium);

        // The status is cancelled from the day it was processed, not from the day cover would have started.
        Assert.AreEqual(PolicyReading.Cancelled, cancelled.Reading);
        Assert.AreEqual(PolicyReading.Cancelled, cancelled.Aggregate.Read(new DateOnly(2026, 12, 28)));
    }

    [TestMethod]
    public async Task ACancellationForAnotherReasonWithoutItsText_IsRefused_AndWritesNothing()
    {
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));
        CancelPolicy useCase = new(repository, new TestClock(RegistryFixture.CancelledAt));

        Error error = (await useCase.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.Other,
            reasonText: "   ",
            "Cancelled for another reason",
            "operator")).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.CancellationReasonInvalid, error.Code.Value);

        PolicyAggregate stored = repository.Policies.Single();
        Assert.AreEqual(PolicyStatus.Issued, stored.Policy.Status);
        Assert.HasCount(1, stored.Transactions);
    }

    [TestMethod]
    public async Task ACancellationOfAnAmendedPolicy_RefundsTheUnearnedPremiumOfItsCurrentVersion()
    {
        LineDefinition line = RegistryFixture.Line();
        InMemoryPolicyRepository repository = new();
        repository.Seed(RegistryFixture.Aggregate(600.00m));

        // Version 2 prices the rest of the term after a limit raise: 720.00 for 275 days is 542.47
        // (docs/phase2-domain.md §9.4).
        ApplyEndorsement endorse = new(
            repository,
            new FakeLineCatalog(line),
            new FakeRatingService(RegistryFixture.Snapshot(720.00m)),
            new TestClock(RegistryFixture.EndorsedAt));
        (await endorse.ExecuteAsync(RegistryFixture.PolicyId, RaiseTheLimit())).ShouldSucceed();

        DateTimeOffset cancelledAt = new(2027, 10, 1, 9, 0, 0, TimeSpan.Zero);
        CancelPolicy cancel = new(repository, new TestClock(cancelledAt));

        OpenedPolicy cancelled = (await cancel.ExecuteAsync(
            RegistryFixture.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            "operator")).ShouldSucceed();

        // 92 days of cover remain of the 275 version 2 prices: round(542.47 × 92/275) = 181.48.
        Assert.AreEqual(2, cancelled.Aggregate.Policy.CurrentVersionNumber);
        Assert.HasCount(2, cancelled.Aggregate.Versions);
        Assert.HasCount(3, cancelled.Aggregate.Transactions);
        Assert.AreEqual(-181.48m, cancelled.Aggregate.Transactions[^1].PremiumChange);
        Assert.AreEqual(new DateOnly(2027, 10, 1), cancelled.Aggregate.Transactions[^1].EffectiveDate);

        // The journal still adds up: 600.00 + 90.42 − 181.48.
        Assert.AreEqual(600.00m, cancelled.Aggregate.Transactions[0].PremiumChange);
        Assert.AreEqual(90.42m, cancelled.Aggregate.Transactions[1].PremiumChange);
        Assert.AreEqual(508.94m, cancelled.WrittenPremium);
        Assert.AreEqual(181.48m, cancelled.Aggregate.RefundedPremium);
        Assert.AreEqual(508.94m, cancelled.EarnedPremium);
    }

    /// <summary>An endorsement that raises the property damage limit to the second limit set of the line.</summary>
    private static EndorsementRequest RaiseTheLimit() => new()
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
}
