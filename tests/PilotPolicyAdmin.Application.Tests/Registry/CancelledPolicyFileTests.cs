using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Tests.Registry;

/// <summary>
/// The policy file of a cancelled policy: the status <c>CANCELLED</c>, the block that says when cover ended
/// and why, and the journal whose last entry is the cancellation (docs/phase2-domain.md §11).
/// </summary>
/// <remarks>
/// A cancelled policy is a record, not a deleted one: what the store keeps of it must come back as the same
/// policy, and a file whose status and journal disagree is refused rather than read as one or the other.
/// </remarks>
[TestClass]
public sealed class CancelledPolicyFileTests
{
    [TestMethod]
    public void ACancelledPolicy_RoundTripsThroughItsFile()
    {
        LineDefinition line = RegistryFixture.Line();
        PolicyAggregate cancelled = CancelledRegistryPolicy();

        string json = PolicyFileDocumentJson.Serialize(PolicyFileDocumentBuilder.Build(cancelled, line));
        PolicyFileDocument file = PolicyFileDocumentJson.Deserialize(json).ShouldSucceed();

        Assert.AreEqual("CANCELLED", file.Policy.Status);
        Assert.IsNotNull(file.Policy.Cancellation);
        Assert.AreEqual("INSURED_REQUEST", file.Policy.Cancellation!.ReasonCode);
        Assert.AreEqual(new DateOnly(2027, 7, 1), file.Policy.Cancellation.EffectiveDate);
        Assert.AreEqual("CANCELLATION", file.Transactions[^1].Type);

        PolicyAggregate restored = PolicyFileDocumentReader.Read(file, line).ShouldSucceed();

        Assert.AreEqual(PolicyStatus.Cancelled, restored.Policy.Status);
        Assert.AreEqual(PolicyReading.Cancelled, restored.Read(new DateOnly(2027, 8, 1)));
        Assert.AreEqual(new DateOnly(2027, 7, 1), restored.Policy.Cancellation!.EffectiveDate);
        Assert.AreEqual(PolicyChangeReason.InsuredRequest, restored.Policy.Cancellation.Reason);
        Assert.HasCount(1, restored.Versions);
        Assert.HasCount(2, restored.Transactions);
        Assert.AreEqual(PolicyTransactionType.Cancellation, restored.Transactions[^1].Type);
        Assert.AreEqual(-302.47m, restored.Transactions[^1].PremiumChange);
        Assert.AreEqual(297.53m, restored.WrittenPremium);
        Assert.AreEqual(302.47m, restored.RefundedPremium);

        // The store writes the same file back: nothing of the cancellation is lost in a round trip.
        string again = PolicyFileDocumentJson.Serialize(PolicyFileDocumentBuilder.Build(restored, line));
        Assert.AreEqual(json, again);
    }

    [TestMethod]
    public void AFileWhoseJournalEndsInACancellationButSaysIssued_IsRefused()
    {
        LineDefinition line = RegistryFixture.Line();
        PolicyFileDocument file = PolicyFileDocumentBuilder.Build(CancelledRegistryPolicy(), line);

        Error error = PolicyFileDocumentReader
            .Read(file with { Policy = file.Policy with { Status = "ISSUED" } }, line)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.RegistryIncomplete, error.Code.Value);
    }

    [TestMethod]
    public void AFileThatSaysCancelledWithoutACancellationInItsJournal_IsRefused()
    {
        LineDefinition line = RegistryFixture.Line();
        PolicyFileDocument registered = PolicyFileDocumentBuilder.Build(RegistryFixture.Aggregate(600.00m), line);
        PolicyFileDocument cancelled = PolicyFileDocumentBuilder.Build(CancelledRegistryPolicy(), line);

        Error error = PolicyFileDocumentReader
            .Read(
                registered with
                {
                    Policy = registered.Policy with
                    {
                        Status = "CANCELLED",
                        Cancellation = cancelled.Policy.Cancellation,
                    },
                },
                line)
            .ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.RegistryIncomplete, error.Code.Value);
    }

    /// <summary>The test policy, cancelled at a day inside its term.</summary>
    private static PolicyAggregate CancelledRegistryPolicy() => RegistryFixture
        .Aggregate(600.00m)
        .Cancel(
            PolicyChangeReason.InsuredRequest,
            reasonText: null,
            "Cancelled at the insured's request",
            "operator",
            RegistryFixture.CancelledAt)
        .ShouldSucceed();
}
