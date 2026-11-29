using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// Cancelling a policy the store holds: the record stays in the registry with the status <c>CANCELLED</c> and
/// the journal gains its <c>CANCELLATION</c> entry, and both survive a reload (docs/phase2-domain.md §4.2, §5).
/// </summary>
/// <remarks>
/// The store is the browser one: a cancellation written by the use case is a string in the storage, and the
/// page reload is a new container reading that string back. A policy that left the list when it was
/// cancelled would fail here, which is the acceptance criterion this test exists for.
/// </remarks>
[TestClass]
public sealed class CancelledPolicyStoreTests
{
    [TestMethod]
    public async Task ACancelledPolicy_StaysInTheRegistry_WithItsStatusAndItsJournal_AfterAReload()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryPage before = await Page(application, PolicyRegistryQuery.All);
        PolicyRegistryRow target = before.Rows.First(row =>
            row.Status == PolicyStatus.Issued && row.Reading == PolicyReading.InForce && row.CurrentVersionNumber > 1);

        OpenedPolicy cancelled = await Succeeded(application.Resolve<CancelPolicy>().ExecuteAsync(
            target.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            RegistryJournalText.Operator));
        Assert.AreEqual(PolicyStatus.Cancelled, cancelled.Aggregate.Policy.Status);

        using ApplicationOverStorage reloaded = application.Reload();

        // Nothing was deleted: the registry holds as many policies as it did, and this one is among them.
        PolicyRegistryPage after = await Page(reloaded, PolicyRegistryQuery.All);
        Assert.AreEqual(before.Total, after.Total);

        PolicyRegistryRow row = after.Rows.Single(candidate => candidate.PolicyId == target.PolicyId);
        Assert.AreEqual(PolicyStatus.Cancelled, row.Status);
        Assert.AreEqual(PolicyReading.Cancelled, row.Reading);
        Assert.AreEqual(reloaded.Clock.Today, row.CancellationEffectiveDate);
        Assert.AreEqual(0m, row.InForcePremium);
        Assert.IsGreaterThan(0m, row.RefundedPremium);
        Assert.AreEqual(target.CurrentVersionNumber, row.CurrentVersionNumber, "A cancellation creates no version.");

        // The journal of the cancelled policy ends with the cancellation, and it is still readable.
        Result<IReadOnlyList<PolicyTransaction>> journal = await reloaded.Journal.ReadJournalAsync(target.PolicyId);
        Assert.IsTrue(journal.IsSuccess, journal.Error?.ToString());
        PolicyTransaction entry = journal.Value[^1];
        Assert.AreEqual(PolicyTransactionType.Cancellation, entry.Type);
        Assert.AreEqual(PolicyChangeReason.InsuredRequest, entry.Cancellation!.Reason);
        Assert.AreEqual(-row.RefundedPremium, entry.PremiumChange);

        // The policy opens after the reload and reads as cancelled: the record replays from the storage.
        PolicyAggregate reopened = await Succeeded(reloaded.Registry.OpenAsync(target.PolicyId));
        Assert.AreEqual(PolicyStatus.Cancelled, reopened.Policy.Status);
        Assert.HasCount(target.CurrentVersionNumber, reopened.Versions);

        // The cancelled policies are what the status filter of the list answers for.
        PolicyRegistryPage cancelledOnly = await Page(reloaded, new PolicyRegistryQuery { Status = PolicyStatus.Cancelled });
        Assert.IsTrue(cancelledOnly.Rows.Any(candidate => candidate.PolicyId == target.PolicyId));
        Assert.IsTrue(
            cancelledOnly.Rows.All(candidate => candidate.Status == PolicyStatus.Cancelled),
            "The status filter answered a policy that is not cancelled.");
    }

    [TestMethod]
    public async Task ASecondCancellation_AfterAReload_IsRefused_AndWritesNothing()
    {
        using ApplicationOverStorage application = ApplicationOverStorage.Start();
        Assert.IsTrue((await application.SeedAsync()).IsSuccess);

        PolicyRegistryRow target = (await Page(application, PolicyRegistryQuery.All)).Rows.First(row =>
            row.Status == PolicyStatus.Issued && row.Reading == PolicyReading.InForce);

        await Succeeded(application.Resolve<CancelPolicy>().ExecuteAsync(
            target.PolicyId,
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            RegistryJournalText.Operator));

        using ApplicationOverStorage reloaded = application.Reload();
        Result<OpenedPolicy> again = await reloaded.Resolve<CancelPolicy>().ExecuteAsync(
            target.PolicyId,
            PolicyChangeReason.Other,
            "The insured changed their mind",
            "Cancelled again",
            RegistryJournalText.Operator);

        Assert.IsTrue(again.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.CancellationAlreadyCancelled, again.Error!.Code.Value);

        PolicyAggregate stored = await Succeeded(reloaded.Registry.OpenAsync(target.PolicyId));
        Assert.HasCount(2, stored.Transactions);
        Assert.HasCount(1, stored.Versions);
    }

    /// <summary>The page the registry answers for a query, on the day of the application.</summary>
    private static async Task<PolicyRegistryPage> Page(ApplicationOverStorage application, PolicyRegistryQuery query)
    {
        Result<PolicyRegistryPage> page = await application.Registry.ListAsync(query, application.Clock.Today);

        Assert.IsTrue(page.IsSuccess, page.Error?.ToString());
        return page.Value;
    }

    /// <summary>The value of a successful result; the test fails with the error otherwise.</summary>
    private static async Task<T> Succeeded<T>(ValueTask<Result<T>> result)
    {
        Result<T> completed = await result;

        Assert.IsTrue(completed.IsSuccess, completed.Error?.ToString());
        return completed.Value;
    }
}
