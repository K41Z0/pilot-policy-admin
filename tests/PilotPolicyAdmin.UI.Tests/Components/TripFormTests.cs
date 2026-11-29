using AngleSharp.Dom;
using Bunit;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The travellers of a trip (docs/policy-rules.md §3, parties): an additional insured is a party of the policy,
/// so the step writes the identity a bound policy needs for it, lets the reader correct the party, and takes the
/// party out of the draft with the traveller (ARCHITECTURE.md §4.12).
/// </summary>
[TestClass]
public sealed class TripFormTests : UiTestContext
{
    [TestMethod]
    public void TheTripStep_WritesTheIdentityOfTheTraveller_IntoTheDraft()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_TRAVEL").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<TripForm>();

        AddTraveller(cut, "Toms Zvaigzne", "110585-12345");

        Party traveller = session.Draft!.Parties.Single(party => party.Roles == PartyRoles.AdditionalInsured);
        Assert.AreEqual("Toms Zvaigzne", traveller.FullName);
        Assert.AreEqual("110585-12345", traveller.Identifier, "The traveller carries the personal code the rules ask of every party.");
        Assert.IsNotNull(traveller.Address, "The traveller carries an address.");
        Assert.AreEqual("Riga", traveller.Address.City);
        Assert.AreEqual("LV-1010", traveller.Address.PostalCode);

        Trip trip = session.Draft.Objects.OfType<Trip>().Single();
        Assert.IsTrue(trip.TravellerPartyIds.Contains(traveller.PartyId), "The traveller is on the trip.");

        Assert.IsFalse(
            session.Report!.Issues.Any(issue =>
                issue.Code.Value == PolicyRuleCodes.PartyIdentityMissing && issue.SubjectId == traveller.PartyId),
            "A traveller the step added breaks no rule of the policy.");
    }

    [TestMethod]
    public void TheTripStep_RemovesTheParty_WhenTheTravellerLeavesTheTrip()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_TRAVEL").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<TripForm>();
        AddTraveller(cut, "Toms Zvaigzne", "110585-12345");

        Party traveller = session.Draft!.Parties.Single(party => party.Roles == PartyRoles.AdditionalInsured);
        RemoveTraveller(cut, "Toms Zvaigzne");

        Assert.IsNull(session.Draft.FindParty(traveller.PartyId), "The party is gone from the draft with the traveller.");
        Assert.HasCount(0, session.Draft.Parties, "The traveller was the only party of the draft.");

        Trip trip = session.Draft.Objects.OfType<Trip>().Single();
        Assert.IsFalse(trip.TravellerPartyIds.Contains(traveller.PartyId), "The traveller is off the trip.");
    }

    [TestMethod]
    public void TheTripStep_KeepsTheNamedInsured_WhenTheReaderTakesItOffTheTrip()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_TRAVEL").IsSuccess);

        Party insured = SaveInsured(session);

        IRenderedComponent<TestHost> cut = RenderInHost<TripForm>();
        RemoveTraveller(cut, insured.FullName!);

        Assert.IsNotNull(session.Draft!.FindParty(insured.PartyId), "The party holds the named insured role and is not a party of the trip alone.");
        Assert.HasCount(0, session.Draft.Objects.OfType<Trip>().Single().TravellerPartyIds, "The trip carries no traveller.");
    }

    [TestMethod]
    public void TheTripStep_ListsAPartyTheTripDoesNotName_SoTheReaderCanRemoveIt()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_TRAVEL").IsSuccess);

        // The party a draft of the previous build kept behind: an additional insured the trip does not name,
        // without a personal code and without an address.
        Guid orphanId = Guid.NewGuid();
        Assert.IsTrue(session.SaveParty(new Party
        {
            PartyId = orphanId,
            Type = PartyType.Individual,
            Roles = PartyRoles.AdditionalInsured,
            FullName = "Toms Zvaigzne",
        }).IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<TripForm>();

        Assert.HasCount(1, cut.FindAll("[data-testid=traveller-row-unlinked]"), "A party the trip does not name is still a party of the policy.");

        cut.Find("[data-testid=traveller-row-unlinked] [data-testid=traveller-remove]").Click();

        Assert.IsNull(session.Draft!.FindParty(orphanId), "The reader removed the party the trip did not name.");
    }

    [TestMethod]
    public void ATravelQuoteWithATraveller_BindsIssuesAndReachesTheRegistry()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_TRAVEL");

        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<TripForm>(0);
            builder.CloseComponent();
            builder.OpenComponent<ReviewStep>(1);
            builder.CloseComponent();
        }));

        AddTraveller(cut, "Toms Zvaigzne", "110585-12345");

        Assert.IsTrue(session.Report!.IsValid, string.Join("; ", session.Report.Blocking));
        Assert.IsFalse(HasAttribute(cut, "bind-policy", "disabled"), "A travel quote with a traveller can be bound.");

        cut.Find("[data-testid=bind-policy]").Click();
        cut.Find("[data-testid=issue-policy]").Click();

        Assert.AreEqual(PolicyStatus.Issued, session.Draft!.Status, "The policy is issued.");

        string registryKey = $"pilot-policy-admin.policy.{session.Draft.PolicyId:D}";
        Assert.IsTrue(
            JSInterop.Invocations["localStorage.setItem"].Any(invocation => (string)invocation.Arguments[0]! == registryKey),
            "The issued policy is written to the registry.");

        string json = session.DocumentJson() ?? throw new AssertFailedException("The issued policy has no document.");
        StringAssert.Contains(json, "\"ADDITIONAL_INSURED\"", "The traveller is a party of the issued document.");
        StringAssert.Contains(json, "110585-12345", "The document identifies the traveller.");
    }

    [TestMethod]
    public void ATravelQuoteWhoseTravellerWasAddedAndRemoved_BindsIssuesAndReachesTheRegistry()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_TRAVEL");

        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<TripForm>(0);
            builder.CloseComponent();
            builder.OpenComponent<ReviewStep>(1);
            builder.CloseComponent();
        }));

        AddTraveller(cut, "Toms Zvaigzne", "110585-12345");
        RemoveTraveller(cut, "Toms Zvaigzne");

        Assert.IsFalse(
            session.Draft!.Parties.Any(party => party.Roles == PartyRoles.AdditionalInsured),
            "The traveller the reader removed is no party of the draft.");
        Assert.IsTrue(session.Report!.IsValid, string.Join("; ", session.Report.Blocking));

        cut.Find("[data-testid=bind-policy]").Click();
        cut.Find("[data-testid=issue-policy]").Click();

        Assert.AreEqual(PolicyStatus.Issued, session.Draft.Status, "The policy of a trip whose traveller was removed is issued.");

        string registryKey = $"pilot-policy-admin.policy.{session.Draft.PolicyId:D}";
        Assert.IsTrue(
            JSInterop.Invocations["localStorage.setItem"].Any(invocation => (string)invocation.Arguments[0]! == registryKey),
            "The issued policy is written to the registry.");
    }

    /// <summary>Fills the traveller of the form and adds it to the trip.</summary>
    private static void AddTraveller(IRenderedComponent<TestHost> cut, string name, string identifier)
    {
        cut.Find("[data-testid=traveller-name]").Change(name);
        cut.Find("[data-testid=traveller-identifier]").Change(identifier);
        cut.Find("[data-testid=traveller-city]").Change("Riga");
        cut.Find("[data-testid=traveller-street]").Change("Brivibas iela 12");
        cut.Find("[data-testid=traveller-postal-code]").Change("LV-1010");
        cut.Find("[data-testid=traveller-add]").Click();
    }

    /// <summary>Clicks the remove action of the row of the traveller with that name.</summary>
    private static void RemoveTraveller(IRenderedComponent<TestHost> cut, string name)
    {
        IElement row = cut.FindAll("[data-testid=traveller-row]")
            .Single(element => element.TextContent.Contains(name, StringComparison.Ordinal));

        row.QuerySelector("[data-testid=traveller-remove]")!.Click();
    }

    /// <summary>Whether the action with that test identity is disabled in the render.</summary>
    private static bool HasAttribute(IRenderedComponent<TestHost> cut, string testId, string name) =>
        cut.Find($"[data-testid={testId}]").HasAttribute(name);

    /// <summary>The named insured of a trip, written as the first step of the wizard writes it.</summary>
    private static Party SaveInsured(WizardSession session)
    {
        Party insured = new()
        {
            PartyId = Guid.NewGuid(),
            Type = PartyType.Individual,
            Roles = PartyRoles.NamedInsured,
            FullName = "Anna Berzina",
            Identifier = "010185-12345",
            DateOfBirth = new DateOnly(1985, 4, 21),
            Address = new Address("LV", "Riga", "Brivibas iela 12", "LV-1010"),
        };

        Assert.IsTrue(session.SaveParty(insured).IsSuccess);
        return insured;
    }
}
