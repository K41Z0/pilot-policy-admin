using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Rating;

/// <summary>
/// The load of a catalog: the lines the worked examples are computed from load, and a catalog the engine
/// cannot price is refused when it loads instead of failing at the first quote
/// (ARCHITECTURE.md §5.4, docs/rating-model-v1.md §4, §9).
/// </summary>
[TestClass]
public sealed class CatalogValidationTests
{
    [TestMethod]
    public void LoadsTheWorkedExamples()
    {
        RatingEngine engine = RatingEngine.Create(
            [RatingTestData.AutoLine(), RatingTestData.TravelLine(), RatingTestData.PropertyLine()]).ShouldSucceed();

        Assert.AreEqual(3, engine.Lines.Count);
    }

    [TestMethod]
    public void RejectsACatalogWithoutALine()
    {
        Assert.AreEqual(RatingErrors.ConfigInvalid, RatingEngine.Create([]).ShouldFail().Code.Value);
    }

    [TestMethod]
    public void RejectsACatalogWithABandGap()
    {
        AssertRejected(RatingTestData.AutoLine() with
        {
            Factors = [Factor((null, 10m, 1.0000m), (20m, null, 1.0000m))],
        });
    }

    [TestMethod]
    public void RejectsACatalogWithOverlappingBands()
    {
        AssertRejected(RatingTestData.AutoLine() with
        {
            Factors = [Factor((null, 10m, 1.0000m), (5m, null, 1.0000m))],
        });
    }

    [TestMethod]
    public void LoadsACatalogWhoseHighestBandIsBounded()
    {
        RatingEngine engine = RatingEngine.Create([RatingTestData.TravelLine()]).ShouldSucceed();

        FactorDefinition duration = engine.Lines[0].Factors.Single(factor => factor.Code == "TRV_DURATION");

        Assert.AreEqual(91m, duration.Bands[^1].Max);
    }

    [TestMethod]
    public void RejectsACatalogWithABandWhoseMultiplierIsNotPositive()
    {
        AssertRejected(RatingTestData.AutoLine() with
        {
            Factors = [Factor((null, null, 0m))],
        });
    }

    [TestMethod]
    public void RejectsACatalogWithALimitSetWhoseMultiplierIsNotPositive()
    {
        LineDefinition line = RatingTestData.AutoLine();
        CoverageDefinition liability = line.Coverages[0];

        AssertRejected(line with
        {
            Coverages = [liability with { LimitSets = [liability.LimitSets[0] with { Multiplier = 0m }] }, .. line.Coverages.Skip(1)],
        });
    }

    [TestMethod]
    public void RejectsACatalogWithACoverageWhoseRateIsNotMoney()
    {
        LineDefinition line = RatingTestData.AutoLine();
        CoverageDefinition liability = line.Coverages[0];

        AssertRejected(line with
        {
            Coverages = [liability with { Rate = new Rate(RateType.Flat, 120.005m) }, .. line.Coverages.Skip(1)],
        });
    }

    [TestMethod]
    public void RejectsACatalogWithACoverageWithoutALabel()
    {
        LineDefinition line = RatingTestData.AutoLine();
        CoverageDefinition liability = line.Coverages[0];

        AssertRejected(line with
        {
            Coverages = [liability with { Label = string.Empty }, .. line.Coverages.Skip(1)],
        });
    }

    [TestMethod]
    public void RejectsAFactorThatPricesACoverageTheLineDoesNotOffer()
    {
        AssertRejected(RatingTestData.AutoLine() with
        {
            Factors =
            [
                new FactorDefinition
                {
                    Code = "AUTO_GLASS",
                    Label = "Glass cover",
                    Kind = FactorKind.Choice,
                    Source = "Q_AUTO_GARAGING",
                    AppliesTo = ["AUTO_WINDSHIELD"],
                    Bands = [new FactorBand("RIGA", "Riga", null, null, 1.0000m)],
                },
            ],
        });
    }

    [TestMethod]
    public void RejectsACoveragePricedFromAnAmountWithoutAnInsuredValueLimit()
    {
        LineDefinition line = RatingTestData.PropertyLine();
        CoverageDefinition dwelling = line.Coverages[0];

        AssertRejected(line with
        {
            Coverages =
            [
                dwelling with
                {
                    LimitSets = [new LimitSet("A_FULL", "Replacement cost", [new LimitEntry(LimitScope.PerOccurrence, 1000m)], 1.0000m)],
                },
                .. line.Coverages.Skip(1),
            ],
        });
    }

    [TestMethod]
    public void RejectsADerivedLimitFromACoverageTheLineDoesNotOffer()
    {
        LineDefinition line = RatingTestData.PropertyLine();
        CoverageDefinition structures = line.Coverages[1];

        AssertRejected(line with
        {
            Coverages =
            [
                line.Coverages[0],
                structures with { LimitSets = [new LimitSet("B_10", "10 per cent of A", [new LimitEntry(LimitScope.SumInsured, 0m, new DerivedFrom("PROP_ZZ", 10m))], 1.0000m)] },
            ],
        });
    }

    [TestMethod]
    public void RejectsACatalogWithATaxRateAboveOne()
    {
        AssertRejected(RatingTestData.AutoLine() with { TaxRate = 1.5m });
    }

    private static void AssertRejected(LineDefinition line) =>
        Assert.AreEqual(RatingErrors.ConfigInvalid, RatingEngine.Create([line]).ShouldFail().Code.Value);

    private static FactorDefinition Factor(params (decimal? Min, decimal? Max, decimal Multiplier)[] bands) => new()
    {
        Code = "AUTO_TEST",
        Label = "Test factor",
        Kind = FactorKind.Range,
        Source = "test.source",
        AppliesTo = ["*"],
        Bands = [.. bands.Select((band, index) => new FactorBand($"BAND_{index + 1}", $"Band {index + 1}", band.Min, band.Max, band.Multiplier))],
    };
}
