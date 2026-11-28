using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>The rules of the insured objects: presence, the kind of the line, the details, the VIN.</summary>
[TestClass]
public sealed class PolicyValidatorObjectTests
{
    private static readonly LineDefinition AutoLine = TestLines.Auto();

    [TestMethod]
    public void Validate_WithoutAnObject_ReportsTheMissingObject()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.RemoveObject(TestDrafts.VehicleId, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.ObjectMissing);
    }

    [TestMethod]
    public void Validate_ATripOnTheAutoLine_ReportsTheType()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetObject(new Trip { ObjectId = TestDrafts.TripId }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("Vehicle", report.ShouldReport(PolicyRuleCodes.ObjectTypeMismatch).Subject);
    }

    [TestMethod]
    public void Validate_AVinOfTheWrongLength_ReportsTheVin()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetObject(TestDrafts.Vehicle(TestDrafts.VehicleId, vin: "JTDBR32E72012345"), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.VinInvalid);
    }

    [TestMethod]
    public void Validate_AVinWithALetterTheStandardExcludes_ReportsTheVin()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetObject(TestDrafts.Vehicle(TestDrafts.VehicleId, vin: "JTDBR32E72012345I"), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.VinInvalid);
    }

    [TestMethod]
    public void Validate_AVehicleWithoutItsModel_ReportsTheDetail()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        Vehicle vehicle = (Vehicle)policy.Objects[0];
        policy.SetObject(vehicle with { Model = null }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("model", report.ShouldReport(PolicyRuleCodes.ObjectDetailsMissing).Subject);
    }

    [TestMethod]
    public void Validate_TwoVehiclesWithOneVin_WarnsAboutTheRepeat()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetObject(TestDrafts.Vehicle(TestDrafts.SecondVehicleId), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual(ValidationLevel.Warn, report.ShouldReport(PolicyRuleCodes.DuplicateVin).Level);
        Assert.IsTrue(report.IsValid);
    }

    [TestMethod]
    public void Validate_ADwellingWithoutAReplacementCost_ReportsTheCost()
    {
        LineDefinition propertyLine = TestLines.Property();
        Policy policy = TestDrafts.PropertyQuote(propertyLine);
        PropertyLocation location = (PropertyLocation)policy.Objects[0];
        policy.SetObject(location with { ReplacementCost = 0m }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, propertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.ReplacementCostInvalid);
    }

    [TestMethod]
    public void Validate_ADwellingWithAProtectionClassOfEleven_ReportsTheDetail()
    {
        LineDefinition propertyLine = TestLines.Property();
        Policy policy = TestDrafts.PropertyQuote(propertyLine);
        PropertyLocation location = (PropertyLocation)policy.Objects[0];
        policy.SetObject(location with { ProtectionClass = 11 }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, propertyLine, PolicyStatus.Quote);

        Assert.AreEqual("protectionClass", report.ShouldReport(PolicyRuleCodes.ObjectDetailsMissing).Subject);
    }

    [TestMethod]
    public void Validate_ATripThatEndsBeforeItStarts_ReportsTheDates()
    {
        LineDefinition travelLine = TestLines.Travel();
        Policy policy = TestDrafts.TravelQuote(travelLine);
        Trip trip = (Trip)policy.Objects[0];
        policy.SetObject(trip with { EndDate = trip.StartDate }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, travelLine, PolicyStatus.Quote);

        Assert.AreEqual("order", report.ShouldReport(PolicyRuleCodes.TripDatesInvalid).Subject);
    }

    [TestMethod]
    public void Validate_ATripWithANegativeCost_ReportsTheCost()
    {
        LineDefinition travelLine = TestLines.Travel();
        Policy policy = TestDrafts.TravelQuote(travelLine);
        Trip trip = (Trip)policy.Objects[0];
        policy.SetObject(trip with { TripCost = -1m }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, travelLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.TripCostInvalid);
    }

    [TestMethod]
    public void Validate_ATripWithATravellerWhoIsNotAParty_ReportsTheTraveller()
    {
        LineDefinition travelLine = TestLines.Travel();
        Policy policy = TestDrafts.TravelQuote(travelLine);
        Trip trip = (Trip)policy.Objects[0];
        policy.SetObject(trip with { TravellerPartyIds = [TestDrafts.CoDriverId] }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, travelLine, PolicyStatus.Quote);

        Assert.AreEqual(TestDrafts.CoDriverId.ToString(), report.ShouldReport(PolicyRuleCodes.TravellerUnknown).Subject);
    }
}
