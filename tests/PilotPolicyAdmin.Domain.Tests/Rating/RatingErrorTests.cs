using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Rating;

/// <summary>
/// The refusals of the engine: a request it cannot price fails with the stable code of
/// docs/rating-model-v1.md §8, and never with a default a quote could be sold at.
/// </summary>
[TestClass]
public sealed class RatingErrorTests
{
    private static readonly RatingEngine AutoEngine = RatingTestData.AutoEngine();

    [TestMethod]
    public void FailsOnAnUnknownCatalogVersion()
    {
        Error error = AutoEngine
            .Rate(RatingTestData.AutoRequest() with { CatalogVersion = 99 })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.CatalogUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnACoverageTheVersionDoesNotOffer()
    {
        Error error = AutoEngine
            .Rate(RatingTestData.AutoRequest() with
            {
                Coverages = [RatingTestData.Selection("AUTO_GLASS", null, RatingTestData.AutoRisk())],
            })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.CoverageUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnARequestThatSelectsNothing()
    {
        Error error = AutoEngine
            .Rate(RatingTestData.AutoRequest() with { Coverages = [] })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.CoverageRequiredMissing, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnAMandatoryCoverageThatIsNotSelected()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        Error error = engine
            .Rate(RatingTestData.TravelRequest() with { Coverages = [RatingTestData.TravelLiability()] })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.CoverageRequiredMissing, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnAMissingFactor()
    {
        Error error = AutoEngine
            .Rate(RatingTestData.AutoRequest(RatingTestData.AutoRiskWithout("Q_AUTO_GARAGING")))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.FactorMissing, error.Code.Value);
    }

    /// <summary>
    /// A named factor misses when the value is not a key a band names. A numeric value misses the same way
    /// when it is above the last band or below the first: the bands of a line need not reach beyond what
    /// the tariff sells, and the value is refused at the counter rather than priced by a guess.
    /// </summary>
    [TestMethod]
    public void FailsOnAValueNoBandNames()
    {
        Error error = AutoEngine
            .Rate(RatingTestData.AutoRequest(RatingTestData.AutoRisk(("Q_AUTO_GARAGING", FactorValue.FromChoice("ATLANTIS")))))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.FactorBandUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnAValueAboveTheLastBand()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        Error error = engine
            .Rate(RatingTestData.TravelRequest(RatingTestData.TravelRisk(("Q_TRV_DATES", FactorValue.FromNumber(120m)))))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.FactorBandUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnAValueOfTheWrongKindForItsFactor()
    {
        Error error = AutoEngine
            .Rate(RatingTestData.AutoRequest(RatingTestData.AutoRisk(("Q_AUTO_GARAGING", FactorValue.FromNumber(1m)))))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.FactorBandUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnALimitSetTheCoverageDoesNotOffer()
    {
        Error error = AutoEngine
            .Rate(Request(RatingTestData.Liability(RatingTestData.AutoRisk(), "BI_999")))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.LimitUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnACoverageWithLimitSetsAndNoLimitSetChosen()
    {
        Error error = AutoEngine
            .Rate(Request(RatingTestData.Selection(
                "AUTO_LIAB_BI",
                null,
                RatingTestData.AutoRisk(),
                RatingTestData.VehicleId,
                limits: [new Limit(LimitScope.PerPerson, 300000m), new Limit(LimitScope.PerAccident, 600000m)])))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.LimitUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnALimitEntryTheSelectionDoesNotCarry()
    {
        Error error = AutoEngine
            .Rate(Request(RatingTestData.Selection(
                "AUTO_LIAB_BI",
                "BI_300_600",
                RatingTestData.AutoRisk(),
                RatingTestData.VehicleId,
                limits: [new Limit(LimitScope.PerPerson, 300000m)])))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.LimitUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnADeductibleTheCoverageDoesNotOffer()
    {
        Error error = AutoEngine
            .Rate(Request(RatingTestData.Comprehensive(RatingTestData.AutoRisk(), deductible: 250m)))
            .ShouldFail();

        Assert.AreEqual(RatingErrors.DeductibleUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnADeductibleGroupChosenTwiceWithDifferentAmounts()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.PropertyLine());

        Error error = engine
            .Rate(new RatingRequest
            {
                LobCode = "LOB_PROPERTY",
                CatalogVersion = 1,
                Coverages =
                [
                    RatingTestData.Dwelling(deductible: 300m),
                    RatingTestData.OtherStructures(deductible: 150m),
                ],
            })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.DeductibleUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnAnAmountTheSelectionDoesNotCarry()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.PropertyLine());

        Error error = engine
            .Rate(new RatingRequest
            {
                LobCode = "LOB_PROPERTY",
                CatalogVersion = 1,
                Coverages = [RatingTestData.Dwelling(insuredValue: 0m)],
            })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.ExposureUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnAPerPersonCoverageWithoutItsTrip()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        Error error = engine
            .Rate(RatingTestData.TravelRequest() with
            {
                Coverages =
                [
                    RatingTestData.Selection(
                        "TRV_MED",
                        "MED_100",
                        RatingTestData.TravelRisk(),
                        objectId: null,
                        limits: [new Limit(LimitScope.PerPerson, 100000m)]),
                ],
            })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.ExposureUnknown, error.Code.Value);
    }

    [TestMethod]
    public void FailsOnATripWithoutTravellers()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        Error error = engine
            .Rate(RatingTestData.TravelRequest() with { Objects = [RatingTestData.Trip(travellers: 0)] })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.ExposureUnknown, error.Code.Value);
    }

    [TestMethod]
    public void RejectsADerivedLimitWhoseBaseIsNotSelected()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.PropertyLine());

        Error error = engine
            .Rate(new RatingRequest
            {
                LobCode = "LOB_PROPERTY",
                CatalogVersion = 1,
                Coverages = [RatingTestData.OtherStructures()],
            })
            .ShouldFail();

        Assert.AreEqual(RatingErrors.ConfigInvalid, error.Code.Value);
    }

    [TestMethod]
    public void PricesADerivedLimitWhoseBaseIsSelected()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.PropertyLine());

        PremiumSnapshot snapshot = engine
            .Rate(new RatingRequest
            {
                LobCode = "LOB_PROPERTY",
                CatalogVersion = 1,
                Coverages = [RatingTestData.Dwelling(), RatingTestData.OtherStructures()],
            })
            .ShouldSucceed();

        PremiumRow structures = snapshot.Rows.Single(row => row.CoverageCode == "PROP_B");

        Assert.AreEqual(16.20m, structures.Base);
        Assert.AreEqual(15.07m, structures.Premium);
    }

    private static RatingRequest Request(params CoverageSelection[] coverages) => new()
    {
        LobCode = "LOB_AUTO",
        CatalogVersion = 1,
        Objects = [new Vehicle { ObjectId = RatingTestData.VehicleId, SumInsured = 28000m }],
        Coverages = coverages,
    };
}
