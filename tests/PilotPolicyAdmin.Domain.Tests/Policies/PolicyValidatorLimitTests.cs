using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>The rules of the limits and the deductibles: from the catalog, positive, inside the limit, one per group.</summary>
[TestClass]
public sealed class PolicyValidatorLimitTests
{
    private static readonly LineDefinition AutoLine = TestLines.Auto();

    private static readonly LineDefinition PropertyLine = TestLines.Property();

    [TestMethod]
    public void Validate_LimitsThatAreNotALimitSet_ReportsTheLimit()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetLimits(TestDrafts.BodilyInjuryId, new Limit(LimitScope.PerPerson, 123456m), new Limit(LimitScope.PerAccident, 600000m));

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CoverageLimitUnknown);
    }

    [TestMethod]
    public void Validate_ALimitOfZero_ReportsTheAmount()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetLimits(TestDrafts.PropertyDamageId, new Limit(LimitScope.PerAccident, 0m));

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.LimitAmountInvalid);
    }

    [TestMethod]
    public void Validate_AnInsuredValueThatDiffersFromTheObject_ReportsTheAmount()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetLimits(TestDrafts.DwellingCoverageId, new Limit(LimitScope.SumInsured, 1000m));

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.SumInsuredMismatch);
    }

    [TestMethod]
    public void Validate_AnInsuredValueLimitWithoutTheValueOfTheObject_ReportsTheObject()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        PropertyLocation location = (PropertyLocation)policy.Objects[0];
        policy.SetObject(location with { SumInsured = null }, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.SumInsuredMissing);
    }

    [TestMethod]
    public void Validate_ADeductibleTheCoverageDoesNotOffer_ReportsTheDeductible()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetDeductibles(
            TestDrafts.DwellingCoverageId,
            new Deductible(DeductibleType.Fixed, 700m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE"));

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.DeductibleUnknown);
    }

    [TestMethod]
    public void Validate_APercentDeductibleAboveOneHundred_ReportsTheType()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetDeductibles(
            TestDrafts.DwellingCoverageId,
            new Deductible(DeductibleType.Percent, 120m, DeductibleBasis.PerClaim));

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.DeductibleInvalid);
    }

    [TestMethod]
    public void Validate_ADeductibleAboveTheLimitItAppliesTo_ReportsTheDeductible()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetLimits(TestDrafts.DwellingCoverageId, new Limit(LimitScope.SumInsured, 100m));
        policy.SetDeductibles(
            TestDrafts.DwellingCoverageId,
            new Deductible(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE"));

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.DeductibleAboveLimit);
    }

    [TestMethod]
    public void Validate_ACoverageThatOffersTheBaseDeductibleButCarriesNone_ReportsTheGroup()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetDeductibles(TestDrafts.OtherStructuresId);

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        Assert.AreEqual("BASE_DEDUCTIBLE", report.ShouldReport(PolicyRuleCodes.DeductibleGroupMissing).Subject);
    }

    [TestMethod]
    public void Validate_ABaseDeductibleChosenTwiceDifferently_ReportsTheConflict()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetDeductibles(
            TestDrafts.OtherStructuresId,
            new Deductible(DeductibleType.Fixed, 150m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE"));

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        Assert.AreEqual("BASE_DEDUCTIBLE", report.ShouldReport(PolicyRuleCodes.DeductibleGroupConflict).Subject);
    }

    [TestMethod]
    public void Validate_OneBaseDeductibleOnEveryCoverageOfTheGroup_HasNoFindings()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetDeductibles(
            TestDrafts.DwellingCoverageId,
            new Deductible(DeductibleType.Fixed, 150m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE"));
        policy.SetDeductibles(
            TestDrafts.OtherStructuresId,
            new Deductible(DeductibleType.Fixed, 150m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE"));

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        report.ShouldHaveNoFindings();
    }
}
