using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;
using MockLineCatalog = PilotPolicyAdmin.Infrastructure.Mock.LineCatalog.LineCatalog;

namespace PilotPolicyAdmin.Domain.Tests.Lines;

/// <summary>
/// The personal auto line as the catalog ships it: eleven coverages, thirteen factors and twelve questions
/// (ARCHITECTURE.md §5.2–§5.5), priced by the engine the domain tests already hold.
/// </summary>
/// <remarks>
/// The catalog is read through its port, so the test proves the line the application will actually quote —
/// not a fixture of the test project. The figures are the worked example of docs/rating-model-v1.md §6, and
/// they are reproduced by the full eleven-coverages line because the example selects seven of them.
/// </remarks>
[TestClass]
public sealed class AutoLineConfigurationTests
{
    private static readonly Guid VehicleId = Guid.Parse("e5a9c318-6f42-4b7d-8c05-1d9e3a7b6c24");

    private static readonly string[] CoverageCodes =
    [
        "AUTO_LIAB_BI", "AUTO_LIAB_PD", "AUTO_LIAB_CSL", "AUTO_MEDPAY", "AUTO_PIP", "AUTO_UM", "AUTO_UIM",
        "AUTO_COMP", "AUTO_COLL", "AUTO_TOWING", "AUTO_RENTAL",
    ];

    [TestMethod]
    public void TheCatalog_ShipsTheAutoLine_AndTheEngineAcceptsEveryLineItHolds()
    {
        IReadOnlyList<LineDefinition> lines = new MockLineCatalog().Lines;

        LineDefinition auto = lines.Single(line => string.Equals(line.Code, "LOB_AUTO", StringComparison.Ordinal));
        Assert.AreEqual("Personal auto", auto.Name);
        Assert.AreEqual(InsuredObjectType.Vehicle, auto.SubjectType);
        Assert.AreEqual("EUR", auto.Currency);
        Assert.AreEqual(1, auto.CatalogVersion);

        RatingEngine engine = RatingEngine.Create(lines).ShouldSucceed();
        CollectionAssert.AreEqual(lines.Select(line => line.Code).ToList(), engine.Lines.Select(line => line.Code).ToList());
    }

    [TestMethod]
    public void TheAutoLine_OffersTheElevenCoveragesOfTheDraftInCatalogOrder()
    {
        CollectionAssert.AreEqual(CoverageCodes.ToList(), Auto().Coverages.Select(coverage => coverage.Code).ToList());
    }

    [TestMethod]
    public void RatesEveryCoverageOfTheAutoLine_EachPricedByItsOwnFactors()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_AUTO",
            CatalogVersion = 1,
            Objects = [new Vehicle { ObjectId = VehicleId, SumInsured = 25000m, CostNew = 28000m }],
            Coverages =
            [
                Select("AUTO_LIAB_BI", "BI_300_600", Accident(600000m), Person(300000m)),
                Select("AUTO_LIAB_PD", "PD_100", Accident(100000m)),
                Select("AUTO_LIAB_CSL", "CSL_500", Accident(500000m)),
                Select("AUTO_MEDPAY", "MP_10", Person(10000m)),
                Select("AUTO_PIP", "PIP_25", Person(25000m)),
                Select("AUTO_UM", "UM_300_600", Accident(600000m), Person(300000m)),
                Select("AUTO_UIM", "UIM_300_600", Accident(600000m), Person(300000m)),
                SelectWithDeductible("AUTO_COMP", "COMP_ACV", Fixed(300m), Insured()),
                SelectWithDeductible("AUTO_COLL", "COLL_ACV", Fixed(300m), Insured()),
                Select("AUTO_TOWING", "TOW_250", Occurrence(250m)),
                Select("AUTO_RENTAL", "RENT_25", Day(25m)),
            ],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();

        CollectionAssert.AreEqual(CoverageCodes.ToList(), snapshot.Rows.Select(row => row.CoverageCode).ToList());
        Assert.IsTrue(snapshot.Rows.All(row => row.Premium > 0m), "Every coverage of the line carries a premium.");
        Assert.AreEqual(snapshot.Rows.Sum(row => row.Premium), snapshot.Net);
    }

    [TestMethod]
    public void RatesTheWorkedExample_TheRowsAndTheTotalOfTheModel()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_AUTO",
            CatalogVersion = 1,
            Objects = [new Vehicle { ObjectId = VehicleId, SumInsured = 25000m, CostNew = 28000m }],
            Coverages =
            [
                Select("AUTO_LIAB_BI", "BI_300_600", Accident(600000m), Person(300000m)),
                Select("AUTO_LIAB_PD", "PD_100", Accident(100000m)),
                Select("AUTO_MEDPAY", "MP_10", Person(10000m)),
                SelectWithDeductible("AUTO_COMP", "COMP_ACV", Fixed(300m), Insured()),
                SelectWithDeductible("AUTO_COLL", "COLL_ACV", Fixed(300m), Insured()),
                Select("AUTO_TOWING", "TOW_250", Occurrence(250m)),
                Select("AUTO_RENTAL", "RENT_25", Day(25m)),
            ],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();

        CollectionAssert.AreEqual(
            new List<decimal> { 151.42m, 65.84m, 26.06m, 90.09m, 185.75m, 11.40m, 19.00m },
            snapshot.Rows.Select(row => row.Premium).ToList());

        Assert.AreEqual(549.56m, snapshot.Net);
        Assert.AreEqual(10.00m, snapshot.Fees);
        Assert.AreEqual(559.56m, snapshot.Total);
        Assert.IsFalse(snapshot.MinimumPremiumApplied);
    }

    [TestMethod]
    public void RatesBelowTheLineFloor_TheMinimumIsItsOwnAdjustment()
    {
        RatingRequest request = new()
        {
            LobCode = "LOB_AUTO",
            CatalogVersion = 1,
            Objects = [new Vehicle { ObjectId = VehicleId, SumInsured = 25000m, CostNew = 28000m }],
            Coverages = [Select("AUTO_RENTAL", "RENT_25", Day(25m))],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();

        Assert.AreEqual(19.00m, snapshot.Rows.Single().Premium);
        Assert.AreEqual(50.00m, snapshot.Net);
        Assert.AreEqual(31.00m, snapshot.Adjustments.Single(adjustment => adjustment.Code == "MIN_PREMIUM").Amount);
        Assert.AreEqual(60.00m, snapshot.Total);
        Assert.IsTrue(snapshot.MinimumPremiumApplied);
    }

    [TestMethod]
    public void TheLiabilityForm_IsARequirementNotAMandatoryFlag()
    {
        LineDefinition auto = Auto();
        CoverageRequirement requirement = auto.Requirements.Single();

        Assert.AreEqual("AUTO_LIABILITY_FORM", requirement.Code);
        CollectionAssert.AreEqual(
            new List<string> { "AUTO_LIAB_BI + AUTO_LIAB_PD", "AUTO_LIAB_CSL" },
            requirement.Alternatives.Select(alternative => string.Join(" + ", alternative)).ToList());

        Assert.IsFalse(auto.FindCoverage("AUTO_LIAB_BI")!.Mandatory);
        Assert.IsFalse(auto.FindCoverage("AUTO_LIAB_PD")!.Mandatory);
        Assert.IsFalse(auto.FindCoverage("AUTO_LIAB_CSL")!.Mandatory);
    }

    [TestMethod]
    public void AFinancedVehicle_RequiresComprehensiveAndCollision()
    {
        LineDefinition auto = Auto();

        CollectionAssert.AreEquivalent(
            new List<string> { "AUTO_COMP", "AUTO_COLL" },
            auto.RequiredWhenFinanced.ToList());

        QuestionDefinition ownership = auto.FindQuestion("Q_AUTO_OWNERSHIP")!;
        foreach (string option in new[] { "LEASED", "FINANCED" })
        {
            CollectionAssert.AreEquivalent(
                new List<string> { "AUTO_COMP", "AUTO_COLL" },
                ownership.Effects
                    .Where(effect => effect.Kind == QuestionEffectKind.RequireCoverage
                        && string.Equals(effect.AnswerKey, option, StringComparison.Ordinal))
                    .Select(effect => effect.Target!)
                    .ToList());
        }
    }

    [TestMethod]
    public void EveryQuestionAndFactor_ReferencesOnlyWhatTheLineDeclares()
    {
        LineDefinition auto = Auto();

        foreach (QuestionDefinition question in auto.Questions)
        {
            Assert.AreEqual(1, question.Version, $"{question.Code} carries version 1.");
            Assert.IsTrue(question.Options.Distinct(StringComparer.Ordinal).Count() == question.Options.Count,
                $"{question.Code} repeats an option.");
            Assert.IsTrue(
                question.AnswerType == AnswerType.Choice ? question.Options.Count > 0 : question.Options.Count == 0,
                $"{question.Code} publishes options exactly when it is a choice.");

            if (question.ShowWhen is { } condition)
            {
                QuestionDefinition deciding = auto.FindQuestion(condition.QuestionCode)
                    ?? throw new AssertFailedException($"{question.Code} is shown by a question the line does not ask.");
                Assert.IsTrue(condition.AnswerKeys.All(deciding.Options.Contains), $"{question.Code} is shown by an answer the deciding question does not offer.");
            }

            foreach (QuestionEffect effect in question.Effects)
            {
                switch (effect.Kind)
                {
                    case QuestionEffectKind.Factor:
                        Assert.IsTrue(auto.Factors.Any(factor => factor.Code == effect.Target),
                            $"{question.Code} names the factor {effect.Target}, which the line does not declare.");
                        break;
                    case QuestionEffectKind.RequireCoverage:
                        Assert.IsNotNull(auto.FindCoverage(effect.Target!),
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

        foreach (FactorDefinition factor in auto.Factors)
        {
            Assert.IsTrue(factor.AppliesTo.Count > 0, $"{factor.Code} prices no coverage.");
            Assert.IsTrue(factor.AppliesTo.All(code => code == "*" || auto.FindCoverage(code) is not null),
                $"{factor.Code} prices a coverage the line does not offer.");

            // A source that names a question the line does not ask can never be priced: the request would
            // have no value for it and every quote would be refused. A sum of questions is checked term by term.
            foreach (string term in factor.Source.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (term.StartsWith("Q_", StringComparison.Ordinal))
                {
                    Assert.IsNotNull(auto.FindQuestion(term),
                        $"{factor.Code} reads {term}, which the line does not ask.");
                }
            }

            if (auto.FindQuestion(factor.Source) is { } source)
            {
                Assert.IsTrue(
                    source.Effects.Any(effect => effect.Kind == QuestionEffectKind.Factor && effect.Target == factor.Code),
                    $"{factor.Code} reads {source.Code}, but that question does not name it.");
                Assert.IsTrue(
                    factor.Kind == FactorKind.Choice ? source.AnswerType == AnswerType.Choice : source.AnswerType == AnswerType.WholeNumber,
                    $"{factor.Code} reads {source.Code} as {factor.Kind}, which the answer type does not give.");

                if (factor.Kind == FactorKind.Choice)
                {
                    CollectionAssert.AreEquivalent(source.Options.ToList(), factor.Bands.Select(band => band.Key).ToList(),
                        $"{factor.Code} does not band every answer of {source.Code}.");
                }
            }
        }
    }

    [TestMethod]
    public void TheCompositeRecordFactor_ReadsBothQuestionsThatFeedIt()
    {
        FactorDefinition record = Auto().Factors.Single(factor => factor.Code == "AUTO_RECORD_POINTS");

        Assert.AreEqual("Q_AUTO_PRIOR_LOSSES + Q_AUTO_VIOLATIONS", record.Source);

        foreach (string questionCode in record.Source.Split(" + ", StringSplitOptions.RemoveEmptyEntries))
        {
            QuestionDefinition question = Auto().FindQuestion(questionCode)
                ?? throw new AssertFailedException($"The record factor reads {questionCode}, which the line does not ask.");
            Assert.IsTrue(
                question.Effects.Any(effect => effect.Kind == QuestionEffectKind.Factor && effect.Target == record.Code),
                $"{questionCode} does not name the record factor it feeds.");
        }
    }

    private static LineDefinition Auto() =>
        new MockLineCatalog().Lines.Single(line => string.Equals(line.Code, "LOB_AUTO", StringComparison.Ordinal));

    private static RatingEngine Engine() => RatingEngine.Create(new MockLineCatalog().Lines).ShouldSucceed();

    /// <summary>
    /// The risk of the worked example of docs/rating-model-v1.md §6: a vehicle of 28,000 when new and six
    /// years old, garaged in Riga, a driver of 34 with twelve years of licence, 15,000 km a year, a 20 km
    /// commute, full safety devices, a theft device and continuous prior insurance.
    /// </summary>
    private static Dictionary<string, FactorValue> Risk() => new(StringComparer.Ordinal)
    {
        ["Q_AUTO_GARAGING"] = FactorValue.FromChoice("RIGA"),
        ["driver.age"] = FactorValue.FromNumber(34m),
        ["driver.licenseYears"] = FactorValue.FromNumber(12m),
        ["Q_AUTO_USAGE"] = FactorValue.FromChoice("COMMUTE"),
        ["Q_AUTO_ANNUAL_MILEAGE"] = FactorValue.FromNumber(15000m),
        ["Q_AUTO_COMMUTE_KM"] = FactorValue.FromNumber(20m),
        ["policy.objects(VEHICLE).count"] = FactorValue.FromNumber(1m),
        ["Q_AUTO_PRIOR_LOSSES + Q_AUTO_VIOLATIONS"] = FactorValue.FromNumber(0m),
        ["Q_AUTO_PRIOR_INSURANCE"] = FactorValue.FromChoice("PRIOR_YES"),
        ["vehicle.costNew"] = FactorValue.FromNumber(28000m),
        ["vehicle.safety"] = FactorValue.FromChoice("SAFE_FULL"),
        ["vehicle.antiTheft"] = FactorValue.FromChoice("AT_YES"),
        ["vehicle.age"] = FactorValue.FromNumber(6m),
    };

    private static CoverageSelection Select(
        string coverageCode,
        string limitSetKey,
        params Limit[] limits) => Select(coverageCode, limitSetKey, limits, deductible: null);

    private static CoverageSelection SelectWithDeductible(
        string coverageCode,
        string limitSetKey,
        Deductible deductible,
        params Limit[] limits) => Select(coverageCode, limitSetKey, limits, deductible);

    private static CoverageSelection Select(
        string coverageCode,
        string limitSetKey,
        Limit[] limits,
        Deductible? deductible) => new()
        {
            CoverageCode = coverageCode,
            ObjectId = VehicleId,
            LimitSetKey = limitSetKey,
            Deductible = deductible,
            Limits = limits,
            FactorValues = Risk(),
        };

    private static Limit Accident(decimal amount) => new(LimitScope.PerAccident, amount);

    private static Limit Person(decimal amount) => new(LimitScope.PerPerson, amount);

    private static Limit Occurrence(decimal amount) => new(LimitScope.PerOccurrence, amount);

    private static Limit Day(decimal amount) => new(LimitScope.PerDay, amount);

    private static Limit Insured() => new(LimitScope.SumInsured, 25000m);

    private static Deductible Fixed(decimal amount) =>
        new(DeductibleType.Fixed, amount, DeductibleBasis.PerClaim);
}
