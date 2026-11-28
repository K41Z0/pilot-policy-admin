using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>
/// The referrals a thresold produces on a period and on an age — the travel line's rules about a trip that
/// is too long and a traveller who is too old.
/// </summary>
[TestClass]
public sealed class PolicyValidatorThresholdTests
{
    private static readonly LineDefinition TravelLine = TestLines.Travel();

    [TestMethod]
    public void Validate_ATripLongerThanTheLineAllows_RefersThePolicy()
    {
        Policy policy = TestDrafts.TravelQuote(TravelLine);
        DateOnly start = new(2027, 3, 1);
        DateOnly end = start.AddDays(119);
        Trip trip = (Trip)policy.Objects[0];
        policy.SetTerm(start, end, TestDrafts.Later).ShouldSucceed();
        policy.SetObject(trip with { EndDate = end }, TestDrafts.Later).ShouldSucceed();
        policy.Answer(TravelLine, "Q_TRV_DATES", new DateRangeValue(start, end)).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, TravelLine, PolicyStatus.Quote);

        Assert.AreEqual(ValidationLevel.Refer, report.ShouldReport("underwriting.trip_duration").Level);
    }

    [TestMethod]
    public void Validate_ATripWithinTheLimit_IsNotReferred()
    {
        Policy policy = TestDrafts.TravelQuote(TravelLine);

        PolicyValidationReport report = PolicyValidator.Validate(policy, TravelLine, PolicyStatus.Quote);

        report.ShouldNotReport("underwriting.trip_duration");
    }

    [TestMethod]
    public void Validate_ATravellerOlderThanTheLineAllows_RefersThePolicy()
    {
        Policy policy = TestDrafts.TravelQuote(TravelLine);
        Party traveller = policy.Parties[0];
        policy.SetParty(traveller with { DateOfBirth = new DateOnly(1940, 1, 1) }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, TravelLine, PolicyStatus.Quote);

        Assert.AreEqual(ValidationLevel.Refer, report.ShouldReport("underwriting.traveller_age").Level);
    }

    [TestMethod]
    public void Validate_AThresholdOnAQuestionWithoutANumber_DoesNotFire()
    {
        Policy policy = TestDrafts.AutoQuote(TestLines.Auto());

        PolicyValidationReport report = PolicyValidator.Validate(policy, TestLines.Auto(), PolicyStatus.Quote);

        report.ShouldHaveNoFindings();
    }
}
