using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Rating;

/// <summary>
/// The factors of a line and the two loadings: which of them price a coverage, in which order, and what
/// the chosen limit set and deductible do to the premium (docs/rating-model-v1.md §1, §3, §9).
/// </summary>
[TestClass]
public sealed class RatingFactorTests
{
    private static readonly RatingEngine AutoEngine = RatingTestData.AutoEngine();

    [TestMethod]
    public void AppliesFactorsOnlyWhereTheCatalogDeclaresThem()
    {
        PremiumSnapshot snapshot = AutoEngine.Rate(RatingTestData.AutoRequest()).ShouldSucceed();

        PremiumRow towing = Row(snapshot, "AUTO_TOWING");
        PremiumRow comprehensive = Row(snapshot, "AUTO_COMP");
        PremiumRow liability = Row(snapshot, "AUTO_LIAB_BI");

        CollectionAssert.AreEqual(
            new List<string> { "AUTO_MULTI_VEHICLE", "AUTO_PRIOR_INSURANCE" },
            towing.FactorsApplied.Select(factor => factor.Code).ToList());

        Assert.IsTrue(comprehensive.FactorsApplied.Any(factor => factor.Code == "AUTO_DRIVER_AGE"));
        Assert.IsFalse(towing.FactorsApplied.Any(factor => factor.Code == "AUTO_DRIVER_AGE"));
        Assert.IsFalse(towing.FactorsApplied.Any(factor => factor.Code == "AUTO_SAFETY"));
        Assert.IsFalse(liability.FactorsApplied.Any(factor => factor.Code == "AUTO_THEFT"));
    }

    [TestMethod]
    public void ListsTheFactorsInCatalogOrder()
    {
        PremiumSnapshot snapshot = AutoEngine.Rate(RatingTestData.AutoRequest()).ShouldSucceed();

        CollectionAssert.AreEqual(
            new List<string>
            {
                "AUTO_TERRITORY",
                "AUTO_DRIVER_AGE",
                "AUTO_DRIVER_EXPERIENCE",
                "AUTO_USAGE",
                "AUTO_ANNUAL_MILEAGE",
                "AUTO_COMMUTE_DISTANCE",
                "AUTO_MULTI_VEHICLE",
                "AUTO_RECORD_POINTS",
                "AUTO_PRIOR_INSURANCE",
            },
            Row(snapshot, "AUTO_LIAB_BI").FactorsApplied.Select(factor => factor.Code).ToList());
    }

    [TestMethod]
    public void UsesTheMultiplierOfTheChosenLimitSet()
    {
        IReadOnlyDictionary<string, FactorValue> risk = RatingTestData.AutoRisk();

        PremiumRow higher = Row(
            AutoEngine.Rate(Request(RatingTestData.Liability(risk, "BI_300_600"))).ShouldSucceed(),
            "AUTO_LIAB_BI");
        PremiumRow lower = Row(
            AutoEngine.Rate(Request(RatingTestData.Liability(risk, "BI_100_200"))).ShouldSucceed(),
            "AUTO_LIAB_BI");

        Assert.AreEqual(1.1500m, higher.LimitMultiplier);
        Assert.AreEqual(151.42m, higher.Premium);
        Assert.AreEqual(0.9000m, lower.LimitMultiplier);
        Assert.AreEqual(118.50m, lower.Premium);
    }

    [TestMethod]
    public void UsesTheMultiplierOfTheChosenDeductible()
    {
        IReadOnlyDictionary<string, FactorValue> risk = RatingTestData.AutoRisk();

        PremiumRow higher = Row(
            AutoEngine.Rate(Request(RatingTestData.Comprehensive(risk, deductible: 150m))).ShouldSucceed(),
            "AUTO_COMP");
        PremiumRow lower = Row(
            AutoEngine.Rate(Request(RatingTestData.Comprehensive(risk, deductible: 300m))).ShouldSucceed(),
            "AUTO_COMP");

        Assert.AreEqual(1.0000m, higher.DeductibleMultiplier);
        Assert.AreEqual(100.10m, higher.Premium);
        Assert.AreEqual(0.9000m, lower.DeductibleMultiplier);
        Assert.AreEqual(90.09m, lower.Premium);
    }

    [TestMethod]
    public void TheCorrectionScalesWithTheRatedBase()
    {
        IReadOnlyDictionary<string, FactorValue> risk = RatingTestData.AutoRisk();

        PremiumRow comprehensiveAt150 = Row(
            AutoEngine.Rate(Request(RatingTestData.Comprehensive(risk, deductible: 150m))).ShouldSucceed(),
            "AUTO_COMP");
        PremiumRow comprehensiveAt300 = Row(
            AutoEngine.Rate(Request(RatingTestData.Comprehensive(risk, deductible: 300m))).ShouldSucceed(),
            "AUTO_COMP");
        PremiumRow collisionAt150 = Row(
            AutoEngine.Rate(Request(RatingTestData.Collision(risk, deductible: 150m))).ShouldSucceed(),
            "AUTO_COLL");
        PremiumRow collisionAt300 = Row(
            AutoEngine.Rate(Request(RatingTestData.Collision(risk, deductible: 300m))).ShouldSucceed(),
            "AUTO_COLL");

        Assert.AreEqual(100.10m, comprehensiveAt150.Premium);
        Assert.AreEqual(90.09m, comprehensiveAt300.Premium);
        Assert.AreEqual(206.39m, collisionAt150.Premium);
        Assert.AreEqual(185.75m, collisionAt300.Premium);

        Assert.AreEqual(10.01m, comprehensiveAt150.Premium - comprehensiveAt300.Premium);
        Assert.AreEqual(20.64m, collisionAt150.Premium - collisionAt300.Premium);
    }

    private static RatingRequest Request(params CoverageSelection[] coverages) => new()
    {
        LobCode = "LOB_AUTO",
        CatalogVersion = 1,
        Objects = [new Vehicle { ObjectId = RatingTestData.VehicleId, SumInsured = 28000m }],
        Coverages = coverages,
    };

    private static PremiumRow Row(PremiumSnapshot snapshot, string coverageCode) =>
        snapshot.Rows.Single(row => string.Equals(row.CoverageCode, coverageCode, StringComparison.Ordinal));
}
