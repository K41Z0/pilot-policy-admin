using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Application.Tests.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Tests.Policies;

/// <summary>
/// Taking a party out of the draft (ARCHITECTURE.md §4.7): a party the reader created is a record of the draft,
/// and a removal that only names the party in the object leaves it behind, unseen by the wizard and still
/// checked by the rules (docs/policy-rules.md §3, parties).
/// </summary>
[TestClass]
public sealed class RemovePartyTests
{
    private static readonly Guid TravellerId = Guid.Parse("2f7c9d41-5b83-4e60-9a12-7c4d8e5b1f36");

    [TestMethod]
    public void TheUseCase_TakesThePartyOutOfTheDraft_AndOutOfTheDocument()
    {
        Policy draft = DraftWithATraveller();
        RemoveParty useCase = new(new TestClock(RegistryFixture.BoundAt));

        PolicyDocument before = Document(draft);
        Assert.HasCount(2, before.Parties, "The traveller is a party of the document before the removal.");

        useCase.Execute(draft, TravellerId).ShouldSucceed();

        Assert.HasCount(1, draft.Parties, "The party is gone from the draft.");
        Assert.IsNull(draft.FindParty(TravellerId), "No party of the draft carries the identity any more.");

        PolicyDocument after = Document(draft);
        Assert.HasCount(1, after.Parties, "A party that is not in the draft is not in the document.");
        Assert.IsFalse(after.Parties.Any(party => party.PartyId == TravellerId));
    }

    [TestMethod]
    public void TheUseCase_ReportsTheAbsence_OfAPartyTheDraftDoesNotHold()
    {
        Policy draft = DraftWithATraveller();
        RemoveParty useCase = new(new TestClock(RegistryFixture.BoundAt));

        Error error = useCase.Execute(draft, Guid.NewGuid()).ShouldFail();

        Assert.AreEqual(PolicyRuleCodes.NotFound, error.Code.Value);
        Assert.HasCount(2, draft.Parties, "A refused removal leaves the draft as it was.");
    }

    [TestMethod]
    public void TheUseCase_RefusesToChangeABoundPolicy()
    {
        Policy draft = DraftWithATraveller(identified: true);
        draft.Bind(RegistryFixture.Line(), RegistryFixture.PolicyNumber, RegistryFixture.BoundAt).ShouldSucceed();
        RemoveParty useCase = new(new TestClock(RegistryFixture.IssuedAt));

        Error error = useCase.Execute(draft, TravellerId).ShouldFail();

        Assert.AreEqual(PolicyRuleCodes.NotEditable, error.Code.Value);
        Assert.HasCount(2, draft.Parties, "A bound policy is not edited in the pilot.");
    }

    /// <summary>
    /// A quote of the fixture line with the named insured and a traveller: an additional insured without a
    /// personal code and without an address, the party the wizard used to create (docs/policy-rules.md §3),
    /// unless the test needs a party complete enough to be bound.
    /// </summary>
    private static Policy DraftWithATraveller(bool identified = false)
    {
        LineDefinition line = RegistryFixture.Line();
        Policy draft = Policy.Create(
            RegistryFixture.PolicyId,
            line.Code,
            line.CatalogVersion,
            RegistryFixture.QuoteNumber,
            DateOnly.FromDateTime(RegistryFixture.QuotedAt.UtcDateTime),
            RegistryFixture.EffectiveDate,
            RegistryFixture.ExpirationDate,
            "LV",
            line.Currency,
            RegistryFixture.QuotedAt).ShouldSucceed();

        draft.SetParty(RegistryFixture.Content().Parties[0], RegistryFixture.QuotedAt).ShouldSucceed();
        draft.SetObject(RegistryFixture.Content().Objects[0], RegistryFixture.QuotedAt).ShouldSucceed();
        draft.SetCoverage(RegistryFixture.Content().Coverages[0], RegistryFixture.QuotedAt).ShouldSucceed();
        draft.SetParty(
            new Party
            {
                PartyId = TravellerId,
                Type = PartyType.Individual,
                Roles = PartyRoles.AdditionalInsured,
                FullName = "Toms Zvaigzne",
                Identifier = identified ? "110585-12345" : null,
                DateOfBirth = new DateOnly(1985, 5, 11),
                Address = identified
                    ? new Address("LV", "Riga", "Brivibas iela 12", "LV-1010")
                    : null,
            },
            RegistryFixture.QuotedAt).ShouldSucceed();

        return draft;
    }

    private static PolicyDocument Document(Policy draft) =>
        PolicyDocumentBuilder.Build(draft, RegistryFixture.Line(), RegistryFixture.Snapshot(100m));
}
