using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>The rules of the selected coverages: they exist in the catalog, they are attached, they add up.</summary>
[TestClass]
public sealed class PolicyValidatorCoverageTests
{
    private static readonly LineDefinition AutoLine = TestLines.Auto();

    [TestMethod]
    public void Validate_WithoutACoverage_ReportsTheMissingCoverage()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.RemoveCoverage(TestDrafts.BodilyInjuryId, TestDrafts.Later).ShouldSucceed();
        policy.RemoveCoverage(TestDrafts.PropertyDamageId, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CoverageMissing);
    }

    [TestMethod]
    public void Validate_ACoverageTheCatalogDoesNotOffer_ReportsTheCode()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetCoverage(
            TestDrafts.Cover(AutoLine, Guid.NewGuid(), "AUTO_LIAB_BI", [new Limit(LimitScope.PerPerson, 300000m)])
                with
            { Code = "AUTO_GLASS" },
            TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("AUTO_GLASS", report.ShouldReport(PolicyRuleCodes.CoverageUnknown).Subject);
    }

    [TestMethod]
    public void Validate_OneCoverageTwiceOnOneObject_ReportsTheDuplicate()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetCoverage(TestDrafts.BodilyInjury(AutoLine) with { CoverageId = Guid.NewGuid() }, TestDrafts.Later)
            .ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("AUTO_LIAB_BI", report.ShouldReport(PolicyRuleCodes.CoverageDuplicate).Subject);
    }

    [TestMethod]
    public void Validate_AnObjectCoverageWithoutAnObject_ReportsTheObject()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetCoverage(TestDrafts.BodilyInjury(AutoLine) with { ObjectId = null }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CoverageObjectRequired);
    }

    [TestMethod]
    public void Validate_AnObjectCoverageOfAnObjectThatIsNotInTheDraft_ReportsTheObject()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetCoverage(TestDrafts.BodilyInjury(AutoLine) with { ObjectId = TestDrafts.SecondVehicleId }, TestDrafts.Later)
            .ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CoverageObjectUnknown);
    }

    [TestMethod]
    public void Validate_APolicyCoverageWithAnObject_ReportsTheObject()
    {
        LineDefinition propertyLine = TestLines.Property();
        Policy policy = TestDrafts.PropertyQuote(propertyLine);
        Coverage personalLiability = policy.FindCoverage(TestDrafts.PersonalLiabilityId)!;
        policy.SetCoverage(personalLiability with { ObjectId = TestDrafts.DwellingId }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, propertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CoverageObjectForbidden);
    }

    [TestMethod]
    public void Validate_ACoverageOfAnotherCategoryThanTheCatalog_ReportsTheCopy()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetCoverage(TestDrafts.BodilyInjury(AutoLine) with { Category = CoverageCategory.Medical }, TestDrafts.Later)
            .ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CoverageAttributeMismatch);
    }

    [TestMethod]
    public void Validate_WithoutAMandatoryCoverage_ReportsIt()
    {
        LineDefinition propertyLine = TestLines.Property();
        Policy policy = TestDrafts.PropertyQuote(propertyLine);
        policy.RemoveCoverage(TestDrafts.PersonalLiabilityId, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, propertyLine, PolicyStatus.Quote);

        Assert.AreEqual("PROP_E", report.ShouldReport(PolicyRuleCodes.MandatoryCoverageMissing).Subject);
    }

    [TestMethod]
    public void Validate_TheCombinedSingleLimitTogetherWithTheSplitLimit_ReportsTheRequirement()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetCoverage(TestDrafts.Cover(AutoLine, Guid.NewGuid(), "AUTO_LIAB_CSL", [new Limit(LimitScope.Aggregate, 500000m)]), TestDrafts.Later)
            .ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("AUTO_LIABILITY_FORM", report.ShouldReport(PolicyRuleCodes.CoverageRequirementUnmet).Subject);
    }

    [TestMethod]
    public void Validate_TheCombinedSingleLimitAlone_SatisfiesTheRequirement()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.RemoveCoverage(TestDrafts.BodilyInjuryId, TestDrafts.Later).ShouldSucceed();
        policy.RemoveCoverage(TestDrafts.PropertyDamageId, TestDrafts.Later).ShouldSucceed();
        policy.SetCoverage(TestDrafts.Cover(AutoLine, Guid.NewGuid(), "AUTO_LIAB_CSL", [new Limit(LimitScope.Aggregate, 500000m)]), TestDrafts.Later)
            .ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldNotReport(PolicyRuleCodes.CoverageRequirementUnmet);
    }

    [TestMethod]
    public void Validate_ACoverageWithoutALimit_ReportsTheLimit()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetLimits(TestDrafts.BodilyInjuryId);

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CoverageLimitMissing);
    }

    [TestMethod]
    public void Validate_AFinancedVehicleWithoutCollision_ReportsTheCoverage()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        Vehicle vehicle = (Vehicle)policy.Objects[0];
        policy.SetObject(vehicle with { IsLeasedOrFinanced = true }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("AUTO_COLL", report.ShouldReport(PolicyRuleCodes.FinancingCoverageMissing).Subject);
    }

    [TestMethod]
    public void Validate_AFinancedVehicleWithoutALossPayee_ReportsTheParty()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        Vehicle vehicle = (Vehicle)policy.Objects[0];
        policy.SetObject(vehicle with { IsLeasedOrFinanced = true }, TestDrafts.Later).ShouldSucceed();
        policy.SetCoverage(TestDrafts.Collision(AutoLine), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldNotReport(PolicyRuleCodes.FinancingCoverageMissing);
        report.ShouldReport(PolicyRuleCodes.LossPayeeMissing);
    }

    [TestMethod]
    public void Validate_AFinancedVehicleWithCollisionAndALossPayee_HasNoFindings()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        Vehicle vehicle = (Vehicle)policy.Objects[0];
        policy.SetObject(vehicle with { IsLeasedOrFinanced = true }, TestDrafts.Later).ShouldSucceed();
        policy.SetCoverage(TestDrafts.Collision(AutoLine), TestDrafts.Later).ShouldSucceed();
        policy.SetParty(
            TestDrafts.Individual(TestDrafts.CoDriverId, PartyRoles.MortgageeLossPayee, "Luminor Bank"),
            TestDrafts.Later).ShouldSucceed();
        policy.ResolveLimits();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldHaveNoFindings();
    }
}
