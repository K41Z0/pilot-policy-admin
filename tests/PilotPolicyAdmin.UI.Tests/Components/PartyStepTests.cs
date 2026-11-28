using Bunit;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The first step of the wizard: the named insured, written into the draft as the reader types
/// (ARCHITECTURE.md §4.12).
/// </summary>
[TestClass]
public sealed class PartyStepTests : UiTestContext
{
    [TestMethod]
    public void ThePartyStep_WritesThePartyOfTheDraft_AsTheReaderTypes()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PartyStep>();

        cut.Find("[data-testid=party-full-name]").Change("Anna Berzina");
        cut.Find("[data-testid=party-city]").Change("Riga");

        Party insured = session.Draft!.Parties.Single(party => party.Roles.HasFlag(PartyRoles.NamedInsured));
        Assert.AreEqual("Anna Berzina", insured.FullName);
        Assert.AreEqual("Riga", insured.Address!.City);
        Assert.AreEqual("LV", insured.Address.Country, "The country starts at the jurisdiction of the pilot.");
    }

    [TestMethod]
    public void ThePartyStep_KeepsOneParty_WhenTheSameFieldsAreSavedAgain()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PartyStep>();

        cut.Find("[data-testid=party-full-name]").Change("Anna Berzina");
        cut.Find("[data-testid=party-city]").Change("Riga");

        Assert.HasCount(1, session.Draft!.Parties, "A second save replaces the party, it does not add one.");
    }

    [TestMethod]
    public void ThePartyStep_OffersTheDriverRole_OnTheLineThatInsuresAVehicle()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PartyStep>();

        Assert.HasCount(1, cut.FindAll("[data-testid=party-driver]"), "The party of an auto policy may drive the vehicle.");
    }

    [TestMethod]
    [DataRow("LOB_PROPERTY")]
    [DataRow("LOB_TRAVEL")]
    public void ThePartyStep_OffersNoDriverRole_OnALineThatInsuresNoVehicle(string lobCode)
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start(lobCode).IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PartyStep>();

        Assert.HasCount(0, cut.FindAll("[data-testid=party-driver]"), $"{lobCode} has no vehicle to drive.");
        Assert.DoesNotContain(Resolve<UiText>()["field.driver"], cut.Markup, "The driver question is hidden, not only its field.");

        cut.Find("[data-testid=party-full-name]").Change("Janis Ozols");

        Party insured = session.Draft!.Parties.Single(party => party.Roles.HasFlag(PartyRoles.NamedInsured));
        Assert.IsFalse(insured.Roles.HasFlag(PartyRoles.Driver), "The named insured of a line without a vehicle is not a driver.");
    }
}
