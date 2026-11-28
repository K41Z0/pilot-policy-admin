using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>
/// The limits whose amount is not entered: the insured value of the object, and a percentage of another
/// coverage's limit.
/// </summary>
[TestClass]
public sealed class ResolveLimitsTests
{
    private static readonly LineDefinition PropertyLine = TestLines.Property();

    [TestMethod]
    public void ResolveLimits_AnInsuredValueLimit_TakesTheValueOfTheObject()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);

        Limit limit = policy.FindCoverage(TestDrafts.DwellingCoverageId)!.Limits[0];

        Assert.AreEqual(180000m, limit.Amount);
        Assert.IsNull(limit.DerivedFrom);
    }

    [TestMethod]
    public void ResolveLimits_ADerivedLimit_TakesThePublishedPercentageOfItsBase()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);

        Limit limit = policy.FindCoverage(TestDrafts.OtherStructuresId)!.Limits[0];

        Assert.AreEqual(18000m, limit.Amount);
        Assert.AreEqual(new DerivedFrom("PROP_A", 10m), limit.DerivedFrom);
    }

    [TestMethod]
    public void ResolveLimits_AfterTheBaseGrew_RecomputesTheDerivedLimit()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        PropertyLocation location = (PropertyLocation)policy.Objects[0];
        policy.SetObject(location with { SumInsured = 200000m, ReplacementCost = 200000m }, TestDrafts.Later).ShouldSucceed();

        policy.ResolveLimits();

        Assert.AreEqual(200000m, policy.FindCoverage(TestDrafts.DwellingCoverageId)!.Limits[0].Amount);
        Assert.AreEqual(20000m, policy.FindCoverage(TestDrafts.OtherStructuresId)!.Limits[0].Amount);
    }

    [TestMethod]
    public void ResolveLimits_RoundsTheDerivedAmountToCents()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        PropertyLocation location = (PropertyLocation)policy.Objects[0];
        policy.SetObject(location with { SumInsured = 180005m }, TestDrafts.Later).ShouldSucceed();

        policy.ResolveLimits();

        Assert.AreEqual(18000.5m, policy.FindCoverage(TestDrafts.OtherStructuresId)!.Limits[0].Amount);
    }

    [TestMethod]
    public void ResolveLimits_WithoutItsBase_LeavesTheAmountAndTheValidatorReportsIt()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.RemoveCoverage(TestDrafts.DwellingCoverageId, TestDrafts.Later).ShouldSucceed();

        policy.ResolveLimits();

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        Assert.AreEqual(18000m, policy.FindCoverage(TestDrafts.OtherStructuresId)!.Limits[0].Amount);
        report.ShouldReport(PolicyRuleCodes.DerivedBaseMissing);
    }

    [TestMethod]
    public void ResolveLimits_ADerivedLimitThatIsStale_IsReported()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.SetLimits(TestDrafts.OtherStructuresId, new Limit(LimitScope.SumInsured, 18001m, new DerivedFrom("PROP_A", 10m)));

        PolicyValidationReport report = PolicyValidator.Validate(policy, PropertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.DerivedAmountMismatch);
    }

    [TestMethod]
    public void ResolveLimits_OfACoverageTakenOut_IsNotRefreshed()
    {
        Policy policy = TestDrafts.PropertyQuote(PropertyLine);
        policy.RemoveCoverage(TestDrafts.OtherStructuresId, TestDrafts.Later).ShouldSucceed();

        policy.ResolveLimits();

        Assert.AreEqual(18000m, policy.FindCoverage(TestDrafts.OtherStructuresId)!.Limits[0].Amount);
    }
}
