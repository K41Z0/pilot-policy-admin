using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;
using MockLineCatalog = PilotPolicyAdmin.Infrastructure.Mock.LineCatalog.LineCatalog;

namespace PilotPolicyAdmin.Domain.Tests.Lines;

/// <summary>
/// The homeowners line as the catalog ships it: nine coverages, twelve factors and fourteen questions
/// (ARCHITECTURE.md §5.2–§5.5), priced by the engine the domain tests already hold.
/// </summary>
/// <remarks>
/// The catalog is read through its port, so the test proves the line the application will actually quote —
/// not a fixture of the test project. The dwelling is the per-mille coverage of docs/rating-model-v1.md §9:
/// 180,000 of sum insured at 1.1 per mille is a base of 198.00 before factors.
/// </remarks>
[TestClass]
public sealed class PropertyLineConfigurationTests
{
    private static readonly Guid DwellingId = Guid.Parse("6c2d8e14-3f57-4a90-b6d1-84e2f0a9c735");

    private static readonly string[] CoverageCodes =
    [
        "PROP_A", "PROP_B", "PROP_C", "PROP_D", "PROP_E", "PROP_F", "PROP_WATER_BACKUP", "PROP_EARTHQUAKE",
        "PROP_IDENTITY_FRAUD",
    ];

    [TestMethod]
    public void TheCatalog_ShipsThePropertyLine_AndTheEngineAcceptsEveryLineItHolds()
    {
        IReadOnlyList<LineDefinition> lines = new MockLineCatalog().Lines;

        LineDefinition property = lines.Single(line => string.Equals(line.Code, "LOB_PROPERTY", StringComparison.Ordinal));
        Assert.AreEqual("Homeowners", property.Name);
        Assert.AreEqual(InsuredObjectType.PropertyLocation, property.SubjectType);
        Assert.AreEqual("EUR", property.Currency);
        Assert.AreEqual(1, property.CatalogVersion);

        RatingEngine engine = RatingEngine.Create(lines).ShouldSucceed();
        CollectionAssert.AreEqual(lines.Select(line => line.Code).ToList(), engine.Lines.Select(line => line.Code).ToList());
    }

    [TestMethod]
    public void ThePropertyLine_OffersTheNineCoveragesOfTheDraftInCatalogOrder()
    {
        CollectionAssert.AreEqual(CoverageCodes.ToList(), Property().Coverages.Select(coverage => coverage.Code).ToList());
    }

    [TestMethod]
    public void RatesTheDwelling_PerMilleOfItsSumInsured()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_PROPERTY",
            CatalogVersion = 1,
            Objects = [Dwelling()],
            Coverages =
            [
                Select("PROP_A", "A_SUM", SumInsured(180000m), GroupedDeductible(300m)),
                SelectPolicy("PROP_E", "E_300", Occurrence(300000m)),
            ],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();
        PremiumRow dwelling = snapshot.Rows.Single(row => row.CoverageCode == "PROP_A");

        Assert.AreEqual(RateType.PerMille, dwelling.RateType);
        Assert.AreEqual(1.10m, dwelling.RateValue);
        Assert.AreEqual(1m, dwelling.ExposureUnits);
        Assert.AreEqual(198.00m, dwelling.Base);
        Assert.AreEqual(140.56m, dwelling.Premium);
        Assert.AreEqual(0.9300m, dwelling.DeductibleMultiplier);
        Assert.AreEqual(DwellingId, dwelling.ObjectId);
        Assert.IsFalse(snapshot.MinimumPremiumApplied);
    }

    [TestMethod]
    public void RatesTheOtherStructures_AsAPercentageOfTheDwelling()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_PROPERTY",
            CatalogVersion = 1,
            Objects = [Dwelling()],
            Coverages =
            [
                Select("PROP_A", "A_SUM", SumInsured(180000m), GroupedDeductible(300m)),
                Select("PROP_B", "B_10", Derived(18000m, "PROP_A", 10m), GroupedDeductible(300m)),
                SelectPolicy("PROP_E", "E_300", Occurrence(300000m)),
            ],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();
        PremiumRow structures = snapshot.Rows.Single(row => row.CoverageCode == "PROP_B");

        Assert.AreEqual(16.20m, structures.Base);
        Assert.AreEqual(1.0000m, structures.LimitMultiplier);
    }

    [TestMethod]
    public void TheLimitsOfBThroughD_ArePublishedAsDerivationsOfTheDwelling()
    {
        LineDefinition property = Property();

        CollectionAssert.AreEqual(
            new List<string> { "PROP_A 10 %", "PROP_A 20 %" },
            Derivations(property.FindCoverage("PROP_B")!));
        CollectionAssert.AreEqual(
            new List<string> { "PROP_A 50 %", "PROP_A 70 %" },
            Derivations(property.FindCoverage("PROP_C")!));
        CollectionAssert.AreEqual(new List<string> { "PROP_A 20 %" }, Derivations(property.FindCoverage("PROP_D")!));
        CollectionAssert.AreEqual(new List<string> { "PROP_A 100 %" }, Derivations(property.FindCoverage("PROP_EARTHQUAKE")!));
    }

    [TestMethod]
    public void RatesEveryCoverageOfThePropertyLine_EachPricedByItsOwnFactors()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_PROPERTY",
            CatalogVersion = 1,
            Objects = [Dwelling()],
            Coverages =
            [
                Select("PROP_A", "A_SUM", SumInsured(180000m), GroupedDeductible(300m)),
                Select("PROP_B", "B_10", Derived(18000m, "PROP_A", 10m), GroupedDeductible(300m)),
                Select("PROP_C", "C_50", Derived(90000m, "PROP_A", 50m), GroupedDeductible(300m)),
                Select("PROP_D", "D_20", Derived(36000m, "PROP_A", 20m), GroupedDeductible(300m)),
                SelectPolicy("PROP_E", "E_300", Occurrence(300000m)),
                SelectPolicy("PROP_F", "F_3", Person(3000m)),
                Select("PROP_WATER_BACKUP", "WB_5", Occurrence(5000m)),
                Select("PROP_EARTHQUAKE", "EQ_A", Derived(180000m, "PROP_A", 100m), PercentDeductible(5m)),
                SelectPolicy("PROP_IDENTITY_FRAUD", "ID_15", Occurrence(15000m)),
            ],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();

        CollectionAssert.AreEqual(CoverageCodes.ToList(), snapshot.Rows.Select(row => row.CoverageCode).ToList());
        Assert.IsTrue(snapshot.Rows.All(row => row.Premium > 0m), "Every coverage of the line carries a premium.");
        Assert.AreEqual(snapshot.Rows.Sum(row => row.Premium), snapshot.Net);
        Assert.IsFalse(snapshot.MinimumPremiumApplied);
    }

    [TestMethod]
    public void OnlyTheDwellingAndTheLiability_AreMandatory()
    {
        LineDefinition property = Property();

        CollectionAssert.AreEqual(
            new List<string> { "PROP_A", "PROP_E" },
            property.Coverages.Where(coverage => coverage.Mandatory).Select(coverage => coverage.Code).ToList());
    }

    [TestMethod]
    public void TheBaseDeductible_IsOneChoiceForAThroughD()
    {
        LineDefinition property = Property();

        foreach (string code in new[] { "PROP_A", "PROP_B", "PROP_C", "PROP_D" })
        {
            CollectionAssert.AreEqual(
                new List<string> { "BASE_DEDUCTIBLE", "BASE_DEDUCTIBLE", "BASE_DEDUCTIBLE", "BASE_DEDUCTIBLE" },
                property.FindCoverage(code)!.Deductibles.Select(option => option.Group!).ToList(),
                $"{code} carries the base deductible of the policy.");
        }
    }

    [TestMethod]
    public void ABaseDeductibleChosenTwiceDifferently_IsRefused()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_PROPERTY",
            CatalogVersion = 1,
            Objects = [Dwelling()],
            Coverages =
            [
                Select("PROP_A", "A_SUM", SumInsured(180000m), GroupedDeductible(300m)),
                Select("PROP_B", "B_10", Derived(18000m, "PROP_A", 10m), GroupedDeductible(150m)),
                SelectPolicy("PROP_E", "E_300", Occurrence(300000m)),
            ],
        };

        Error error = Engine().Rate(request).ShouldFail();

        Assert.AreEqual(RatingErrors.DeductibleUnknown, error.Code.Value);
    }

    [TestMethod]
    public void ADwellingWithoutItsLiability_IsRefusedAsIncomplete()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_PROPERTY",
            CatalogVersion = 1,
            Objects = [Dwelling()],
            Coverages = [Select("PROP_A", "A_SUM", SumInsured(180000m), GroupedDeductible(300m))],
        };

        Error error = Engine().Rate(request).ShouldFail();

        Assert.AreEqual(RatingErrors.CoverageRequiredMissing, error.Code.Value);
    }

    [TestMethod]
    public void EveryQuestionAndFactor_ReferencesOnlyWhatTheLineDeclares()
    {
        LineDefinition property = Property();

        foreach (QuestionDefinition question in property.Questions)
        {
            Assert.AreEqual(1, question.Version, $"{question.Code} carries version 1.");
            Assert.IsTrue(question.Options.Distinct(StringComparer.Ordinal).Count() == question.Options.Count,
                $"{question.Code} repeats an option.");
            Assert.IsTrue(
                question.AnswerType == AnswerType.Choice ? question.Options.Count > 0 : question.Options.Count == 0,
                $"{question.Code} publishes options exactly when it is a choice.");

            foreach (QuestionEffect effect in question.Effects)
            {
                switch (effect.Kind)
                {
                    case QuestionEffectKind.Factor:
                        Assert.IsTrue(property.Factors.Any(factor => factor.Code == effect.Target),
                            $"{question.Code} names the factor {effect.Target}, which the line does not declare.");
                        break;
                    case QuestionEffectKind.RequireCoverage:
                        Assert.IsNotNull(property.FindCoverage(effect.Target!),
                            $"{question.Code} requires the coverage {effect.Target}, which the line does not offer.");
                        break;
                    case QuestionEffectKind.Refer:
                    case QuestionEffectKind.Decline:
                        Assert.IsNotNull(effect.Reason, $"{question.Code} gives no reason for {effect.Kind}.");
                        Assert.IsTrue(effect.AnswerKey is not null || effect.MinimumValue is not null,
                            $"{question.Code} fires {effect.Kind} on every answer.");
                        break;
                }
            }
        }

        foreach (FactorDefinition factor in property.Factors)
        {
            Assert.IsTrue(factor.AppliesTo.Count > 0, $"{factor.Code} prices no coverage.");
            Assert.IsTrue(factor.AppliesTo.All(code => code == "*" || property.FindCoverage(code) is not null),
                $"{factor.Code} prices a coverage the line does not offer.");

            if (property.FindQuestion(factor.Source) is not { } source)
            {
                continue;
            }

            Assert.IsTrue(
                source.Effects.Any(effect => effect.Kind == QuestionEffectKind.Factor && effect.Target == factor.Code),
                $"{factor.Code} reads {source.Code}, but that question does not name it.");

            if (factor.Kind == FactorKind.Choice)
            {
                Assert.AreEqual(AnswerType.Choice, source.AnswerType,
                    $"{factor.Code} bands the keys of {source.Code}, so {source.Code} is a choice.");
                CollectionAssert.AreEquivalent(source.Options.ToList(), factor.Bands.Select(band => band.Key).ToList(),
                    $"{factor.Code} does not band every answer of {source.Code}.");
            }
            else
            {
                Assert.AreEqual(AnswerType.WholeNumber, source.AnswerType,
                    $"{factor.Code} bands the number of {source.Code}, so {source.Code} asks a number.");
            }
        }
    }

    [TestMethod]
    public void TheFactorsOfTheLine_LeaveNoGapAndNoOverlap()
    {
        LineDefinition property = Property();

        foreach (FactorDefinition factor in property.Factors.Where(factor => factor.Kind == FactorKind.Range))
        {
            FactorBand[] ordered = [.. factor.Bands.OrderBy(band => band.Min ?? decimal.MinValue)];
            for (int index = 1; index < ordered.Length; index++)
            {
                Assert.AreEqual(ordered[index - 1].Max, ordered[index].Min,
                    $"{factor.Code} leaves a gap or an overlap at {ordered[index].Key}.");
            }
        }
    }

    private static LineDefinition Property() =>
        new MockLineCatalog().Lines.Single(line => string.Equals(line.Code, "LOB_PROPERTY", StringComparison.Ordinal));

    private static RatingEngine Engine() => RatingEngine.Create(new MockLineCatalog().Lines).ShouldSucceed();

    /// <summary>
    /// The dwelling of the line: a masonry house of 2005, rebuilt for 180,000, roof of ten years in a
    /// territory of protection class 4, owner-occupied as a main home, with a monitored alarm and leak
    /// sensors, without a claim in five years, without a pool or a fuel tank, insured for nine tenths of its
    /// replacement cost.
    /// </summary>
    private static PropertyLocation Dwelling() => new()
    {
        ObjectId = DwellingId,
        SumInsured = 180000m,
        ReplacementCost = 180000m,
        ProtectionClass = 4,
        YearBuilt = 2005,
        RoofAge = 10,
        InsuranceToValuePercent = 90m,
    };

    private static Dictionary<string, FactorValue> Risk() => new(StringComparer.Ordinal)
    {
        ["Q_PROP_CONSTRUCTION"] = FactorValue.FromChoice("MASONRY"),
        ["Q_PROP_YEAR_BUILT"] = FactorValue.FromNumber(2005m),
        ["Q_PROP_ROOF"] = FactorValue.FromNumber(10m),
        ["location.protectionClass"] = FactorValue.FromNumber(4m),
        ["Q_PROP_OCCUPANCY"] = FactorValue.FromChoice("OWNER"),
        ["Q_PROP_USAGE"] = FactorValue.FromChoice("PRIMARY"),
        ["Q_PROP_ALARM"] = FactorValue.FromChoice("ALARM_MONITORED"),
        ["Q_PROP_LEAK"] = FactorValue.FromChoice("YES"),
        ["Q_PROP_PRIOR_CLAIMS"] = FactorValue.FromNumber(0m),
        ["Q_PROP_POOL"] = FactorValue.FromChoice("NO"),
        ["Q_PROP_FUEL_TANK"] = FactorValue.FromChoice("NO"),
        ["location.insuranceToValuePercent"] = FactorValue.FromChoice("COIN_90"),
    };

    private static List<string> Derivations(CoverageDefinition coverage) =>
    [
        .. coverage.LimitSets.SelectMany(set => set.Limits)
            .Where(entry => entry.DerivedFrom is not null)
            .Select(entry => $"{entry.DerivedFrom!.CoverageCode} {entry.DerivedFrom.Percent} %")
            .Distinct(),
    ];

    private static CoverageSelection Select(
        string coverageCode,
        string limitSetKey,
        Limit limit,
        Deductible? deductible = null) => new()
        {
            CoverageCode = coverageCode,
            ObjectId = DwellingId,
            LimitSetKey = limitSetKey,
            Deductible = deductible,
            Limits = [limit],
            FactorValues = Risk(),
        };

    private static CoverageSelection SelectPolicy(string coverageCode, string limitSetKey, Limit limit) => new()
    {
        CoverageCode = coverageCode,
        LimitSetKey = limitSetKey,
        Limits = [limit],
        FactorValues = Risk(),
    };

    private static Limit SumInsured(decimal amount) => new(LimitScope.SumInsured, amount);

    private static Limit Derived(decimal amount, string baseCoverageCode, decimal percent) =>
        new(LimitScope.SumInsured, amount, new DerivedFrom(baseCoverageCode, percent));

    private static Limit Occurrence(decimal amount) => new(LimitScope.PerOccurrence, amount);

    private static Limit Person(decimal amount) => new(LimitScope.PerPerson, amount);

    private static Deductible GroupedDeductible(decimal amount) =>
        new(DeductibleType.Fixed, amount, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE");

    private static Deductible PercentDeductible(decimal percent) =>
        new(DeductibleType.Percent, percent, DeductibleBasis.PerClaim);
}
