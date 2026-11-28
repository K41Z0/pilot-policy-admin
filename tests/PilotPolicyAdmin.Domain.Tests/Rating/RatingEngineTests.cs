using System.Text.Json;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Rating;

/// <summary>
/// The premium of the worked examples of docs/rating-model-v1.md §6: the rows, the adjustments and the
/// totals the model publishes, and the properties the snapshot promises.
/// </summary>
[TestClass]
public sealed class RatingEngineTests
{
    private static readonly RatingEngine AutoEngine = RatingTestData.AutoEngine();

    [TestMethod]
    public void RatesAutoPolicy_TheRowsAndTheTotalOfTheWorkedExample()
    {
        PremiumSnapshot snapshot = AutoEngine.Rate(RatingTestData.AutoRequest()).ShouldSucceed();

        CollectionAssert.AreEqual(
            new List<string>
            {
                "AUTO_LIAB_BI", "AUTO_LIAB_PD", "AUTO_MEDPAY", "AUTO_COMP", "AUTO_COLL", "AUTO_TOWING", "AUTO_RENTAL",
            },
            snapshot.Rows.Select(row => row.CoverageCode).ToList());

        List<decimal> premiums = [.. snapshot.Rows.Select(row => row.Premium)];
        CollectionAssert.AreEqual(
            new List<decimal> { 151.42m, 65.84m, 26.06m, 90.09m, 185.75m, 11.40m, 19.00m },
            premiums);

        Assert.AreEqual(549.56m, snapshot.Net);
        Assert.AreEqual(10.00m, snapshot.Fees);
        Assert.AreEqual(0m, snapshot.TaxRate);
        Assert.AreEqual(0m, snapshot.Tax);
        Assert.AreEqual(559.56m, snapshot.Total);
        Assert.IsFalse(snapshot.MinimumPremiumApplied);
        Assert.AreEqual(RatingEngine.Version, snapshot.EngineVersion);
        Assert.AreNotEqual(Guid.Empty, snapshot.SnapshotId);
        Assert.AreEqual(1, snapshot.Adjustments.Count);
        Assert.AreEqual("POLICY_FEE", snapshot.Adjustments[0].Code);
        Assert.AreEqual(AdjustmentKind.Fee, snapshot.Adjustments[0].Kind);
    }

    [TestMethod]
    public void RatesTravelBelowMinimum_TheMinimumIsItsOwnLine()
    {
        RatingEngine engine = RatingTestData.Engine(RatingTestData.TravelLine());

        PremiumSnapshot snapshot = engine.Rate(RatingTestData.TravelRequest()).ShouldSucceed();

        List<decimal> premiums = [.. snapshot.Rows.Select(row => row.Premium)];
        CollectionAssert.AreEqual(new List<decimal> { 19.13m, 4.25m, 5.31m }, premiums);

        Assert.AreEqual(2, snapshot.Adjustments.Count);
        Assert.AreEqual("MIN_PREMIUM", snapshot.Adjustments[0].Code);
        Assert.AreEqual(AdjustmentKind.Minimum, snapshot.Adjustments[0].Kind);
        Assert.AreEqual(21.31m, snapshot.Adjustments[0].Amount);
        Assert.AreEqual("POLICY_FEE", snapshot.Adjustments[1].Code);
        Assert.AreEqual(10.00m, snapshot.Adjustments[1].Amount);
        Assert.AreEqual(50.00m, snapshot.Net);
        Assert.AreEqual(10.00m, snapshot.Fees);
        Assert.AreEqual(60.00m, snapshot.Total);
        Assert.IsTrue(snapshot.MinimumPremiumApplied);
    }

    [TestMethod]
    public void RatesTheSameRequestTwice_ToTheSameBytes()
    {
        RatingRequest request = RatingTestData.AutoRequest();

        string first = JsonSerializer.Serialize(AutoEngine.Rate(request).ShouldSucceed());
        string second = JsonSerializer.Serialize(AutoEngine.Rate(request).ShouldSucceed());

        Assert.AreEqual(first, second);
    }

    [TestMethod]
    public void PricesTheRowsInCatalogOrder_WhateverTheOrderOfTheRequest()
    {
        RatingRequest request = RatingTestData.AutoRequest();

        PremiumSnapshot snapshot = AutoEngine
            .Rate(request with { Coverages = [.. request.Coverages.Reverse()] })
            .ShouldSucceed();

        Assert.AreEqual("AUTO_LIAB_BI", snapshot.Rows[0].CoverageCode);
        Assert.AreEqual("AUTO_RENTAL", snapshot.Rows[^1].CoverageCode);
    }

    [TestMethod]
    public void EveryRowAddsUpFromWhatItCarries()
    {
        PremiumSnapshot snapshot = AutoEngine.Rate(RatingTestData.AutoRequest()).ShouldSucceed();

        foreach (PremiumRow row in snapshot.Rows)
        {
            decimal factorProduct = row.FactorsApplied.Aggregate(1m, (product, factor) => product * factor.Multiplier);
            decimal recomputed = Math.Round(
                row.Base * factorProduct * row.LimitMultiplier * row.DeductibleMultiplier,
                2,
                MidpointRounding.AwayFromZero);

            Assert.AreEqual(row.Premium, recomputed, row.CoverageCode);
        }

        decimal minimum = snapshot.Adjustments
            .Where(adjustment => adjustment.Kind == AdjustmentKind.Minimum)
            .Sum(adjustment => adjustment.Amount);

        Assert.AreEqual(snapshot.Rows.Sum(row => row.Premium) + minimum, snapshot.Net);
        Assert.AreEqual(snapshot.Net + snapshot.Fees + snapshot.Tax, snapshot.Total);
    }

    [TestMethod]
    public void AppliesTheTaxToTheNetAndTheFeesOnce()
    {
        LineDefinition taxed = RatingTestData.TravelLine() with { TaxRate = 0.21m };

        PremiumSnapshot snapshot = RatingTestData.Engine(taxed).Rate(RatingTestData.TravelRequest()).ShouldSucceed();

        Assert.AreEqual(50.00m, snapshot.Net);
        Assert.AreEqual(10.00m, snapshot.Fees);
        Assert.AreEqual(12.60m, snapshot.Tax);
        Assert.AreEqual(72.60m, snapshot.Total);
    }

    [TestMethod]
    public void RoundsTheRowOnce_HalfAwayFromZero()
    {
        LineDefinition line = new()
        {
            Code = "LOB_AUTO",
            Name = "Rounded rate",
            SubjectType = Domain.Policies.InsuredObjectType.Vehicle,
            Currency = "EUR",
            Coverages =
            [
                new CoverageDefinition
                {
                    Code = "AUTO_ROUND",
                    Label = "A rounded premium",
                    Category = Domain.Policies.CoverageCategory.Property,
                    Scope = Domain.Policies.CoverageScope.PerObject,
                    Basis = ExposureBasis.PerVehicleYear,
                    Rate = new Rate(RateType.Flat, 10.00m),
                    LimitSets = [new LimitSet("ROUND_ALL", "All", [new LimitEntry(Domain.Policies.LimitScope.PerOccurrence, 1000m)], 1.0000m)],
                },
            ],
            Factors =
            [
                new FactorDefinition
                {
                    Code = "AUTO_HALF",
                    Label = "A half-cent factor",
                    Kind = FactorKind.Range,
                    Source = "test.half",
                    AppliesTo = ["*"],
                    Bands = [new FactorBand("ALL", "All", null, null, 1.0005m)],
                },
            ],
        };

        PremiumRow row = SingleRow(
            RatingTestData.Engine(line).Rate(new RatingRequest
            {
                LobCode = "LOB_AUTO",
                CatalogVersion = 1,
                Coverages =
                [
                    RatingTestData.Selection(
                        "AUTO_ROUND",
                        "ROUND_ALL",
                        new Dictionary<string, FactorValue>(StringComparer.Ordinal) { ["test.half"] = FactorValue.FromNumber(1m) },
                        limits: [new Limit(LimitScope.PerOccurrence, 1000m)]),
                ],
            }).ShouldSucceed());

        Assert.AreEqual(10.00m, row.Base);
        Assert.AreEqual(10.01m, row.Premium);
    }

    private static PremiumRow SingleRow(PremiumSnapshot snapshot) => snapshot.Rows.Single();
}
