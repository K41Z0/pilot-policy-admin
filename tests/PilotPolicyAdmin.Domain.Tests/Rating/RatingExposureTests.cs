using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Rating;

/// <summary>
/// The exposure of a coverage: how many units a row prices, and the amount a per-mille or a percentage
/// rate is applied to (docs/rating-model-v1.md §2, §9).
/// </summary>
[TestClass]
public sealed class RatingExposureTests
{
    [TestMethod]
    public void PerMilleRate_IsAppliedToTheInsuredValueThePolicyResolved()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.PropertyLine());

        PremiumSnapshot snapshot = engine.Rate(new RatingRequest
        {
            LobCode = "LOB_PROPERTY",
            CatalogVersion = 1,
            Objects = [new PropertyLocation { ObjectId = RatingTestData.DwellingId, SumInsured = 180000m }],
            Coverages = [RatingTestData.Dwelling()],
        }).ShouldSucceed();

        PremiumRow row = snapshot.Rows.Single();

        Assert.AreEqual(RateType.PerMille, row.RateType);
        Assert.AreEqual(1.1m, row.RateValue);
        Assert.AreEqual(1m, row.ExposureUnits);
        Assert.AreEqual(198.00m, row.Base);
        Assert.AreEqual(184.14m, row.Premium);
    }

    [TestMethod]
    public void PercentOfExposureRate_IsAppliedToTheCostOfTheTrip()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        PremiumSnapshot snapshot = engine.Rate(RatingTestData.TravelRequest() with
        {
            Coverages = [RatingTestData.TravelMedical(), RatingTestData.TravelCancellation()],
        }).ShouldSucceed();

        PremiumRow cancellation = snapshot.Rows.Single(row => row.CoverageCode == "TRV_CANCEL");

        Assert.AreEqual(RateType.PercentOfExposure, cancellation.RateType);
        Assert.AreEqual(4.5m, cancellation.RateValue);
        Assert.AreEqual(1m, cancellation.ExposureUnits);
        Assert.AreEqual(117.00m, cancellation.Base);
        Assert.AreEqual(99.45m, cancellation.Premium);
    }

    [TestMethod]
    public void PerPersonExposure_CountsTheTravellersOfTheTrip()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        PremiumSnapshot snapshot = engine.Rate(RatingTestData.TravelRequest(travellers: 2)).ShouldSucceed();

        PremiumRow medical = snapshot.Rows.Single(row => row.CoverageCode == "TRV_MED");

        Assert.AreEqual(2m, medical.ExposureUnits);
        Assert.AreEqual(36.00m, medical.Base);
        Assert.AreEqual(38.25m, medical.Premium);
    }

    [TestMethod]
    public void APolicyScopeCoverage_PricesOnePolicy()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        PremiumSnapshot snapshot = engine.Rate(RatingTestData.TravelRequest()).ShouldSucceed();

        PremiumRow liability = snapshot.Rows.Single(row => row.CoverageCode == "TRV_LIAB");

        Assert.AreEqual(1m, liability.ExposureUnits);
        Assert.AreEqual(4.00m, liability.Base);
        Assert.AreEqual(4.25m, liability.Premium);
    }

    [TestMethod]
    public void APerObjectCoverage_PricesOneVehiclePerRow()
    {
        RatingEngine engine = RatingTestData.AutoEngine();

        PremiumSnapshot snapshot = engine.Rate(RatingTestData.AutoRequest()).ShouldSucceed();

        PremiumRow liability = snapshot.Rows.Single(row => row.CoverageCode == "AUTO_LIAB_BI");

        Assert.AreEqual(1m, liability.ExposureUnits);
        Assert.AreEqual(120.00m, liability.Base);
        Assert.AreEqual(RatingTestData.VehicleId, liability.ObjectId);
    }
}
