using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>The rules of the parties: presence, the named insured, roles, completeness.</summary>
[TestClass]
public sealed class PolicyValidatorPartyTests
{
    private static readonly LineDefinition AutoLine = TestLines.Auto();

    [TestMethod]
    public void Validate_WithoutAParty_ReportsTheMissingParty()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.RemoveParty(TestDrafts.NamedInsuredId, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.PartyMissing);
    }

    [TestMethod]
    public void Validate_WithTwoNamedInsureds_ReportsTheCount()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetParty(TestDrafts.Individual(TestDrafts.CoDriverId, PartyRoles.Driver | PartyRoles.NamedInsured), TestDrafts.Later)
            .ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("2", report.ShouldReport(PolicyRuleCodes.NamedInsuredCount).Subject);
    }

    [TestMethod]
    public void Validate_APartyWithoutARole_ReportsTheRole()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetParty(TestDrafts.Individual(TestDrafts.CoDriverId, PartyRoles.None), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.PartyRoleMissing);
    }

    [TestMethod]
    public void Validate_AnOrganizationWithADateOfBirth_ReportsTheTypeFields()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetParty(
            new Party
            {
                PartyId = TestDrafts.NamedInsuredId,
                Type = PartyType.Organization,
                Roles = PartyRoles.NamedInsured,
                LegalName = "SIA Example",
                Identifier = "40000000000",
                DateOfBirth = new DateOnly(1992, 3, 14),
                Address = TestDrafts.Address(),
            },
            TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.PartyTypeFields);
    }

    [TestMethod]
    public void Validate_AQuoteWithoutAPartyAddress_HasNoFindings()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        Party party = policy.Parties[0];
        policy.SetParty(party with { Address = null, Identifier = null }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldHaveNoFindings();
    }

    [TestMethod]
    public void Validate_ABoundPolicyWithoutAPartyAddress_ReportsTheIdentity()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        Party party = policy.Parties[0];
        policy.SetParty(party with { Address = null }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Bound);

        Assert.AreEqual("address", report.ShouldReport(PolicyRuleCodes.PartyIdentityMissing).Subject);
    }

    [TestMethod]
    public void Validate_ABoundPartyWithoutAnIdentifier_ReportsTheIdentifier()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        Party party = policy.Parties[0];
        policy.SetParty(party with { Identifier = null }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Bound);

        Assert.AreEqual("identifier", report.ShouldReport(PolicyRuleCodes.PartyIdentityMissing).Subject);
    }

    [TestMethod]
    public void Validate_ABoundDriverWithoutALicence_ReportsTheDriver()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        Party driver = policy.Parties[0];
        policy.SetParty(driver with { LicenseSince = null }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Bound);

        report.ShouldReport(PolicyRuleCodes.DriverIncomplete);
    }
}
