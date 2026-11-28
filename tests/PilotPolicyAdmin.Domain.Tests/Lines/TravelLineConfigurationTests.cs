using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Tests.TestData;
using MockLineCatalog = PilotPolicyAdmin.Infrastructure.Mock.LineCatalog.LineCatalog;

namespace PilotPolicyAdmin.Domain.Tests.Lines;

/// <summary>
/// The travel line as the catalog ships it: nine coverages, eight factors and ten questions
/// (ARCHITECTURE.md §5.2–§5.5), priced by the engine the domain tests already hold.
/// </summary>
/// <remarks>
/// The catalog is read through its port, so the test proves the line the application will actually quote —
/// not a fixture of the test project. The figures are the worked example of docs/rating-model-v1.md §6: one
/// traveller of 41 in Spain for ten days on the standard plan, medical 100,000, liability 100,000 and
/// accidental death 50,000, which the line minimum lifts to a net premium of 50.00.
/// </remarks>
[TestClass]
public sealed class TravelLineConfigurationTests
{
    private static readonly Guid TripId = Guid.Parse("0b7f3a52-9c41-4d1e-8a6f-2d5c7e9b1f03");
    private static readonly Guid TravellerId = Guid.Parse("a41c7f29-5d63-4b08-9e17-3c6d2f8b540a");
    private static readonly Guid SecondTravellerId = Guid.Parse("1e9d3b64-8a27-4c50-b3f6-7d2a4e9c8165");

    private static readonly string[] CoverageCodes =
    [
        "TRV_MED", "TRV_EVAC", "TRV_CANCEL", "TRV_INTERRUPT", "TRV_BAGGAGE", "TRV_BAG_DELAY", "TRV_DELAY",
        "TRV_LIAB", "TRV_AD_D",
    ];

    [TestMethod]
    public void TheCatalog_ShipsTheTravelLine_AndTheEngineAcceptsEveryLineItHolds()
    {
        IReadOnlyList<LineDefinition> lines = new MockLineCatalog().Lines;

        LineDefinition travel = lines.Single(line => string.Equals(line.Code, "LOB_TRAVEL", StringComparison.Ordinal));
        Assert.AreEqual("Travel", travel.Name);
        Assert.AreEqual(InsuredObjectType.Trip, travel.SubjectType);
        Assert.AreEqual("EUR", travel.Currency);
        Assert.AreEqual(1, travel.CatalogVersion);

        RatingEngine engine = RatingEngine.Create(lines).ShouldSucceed();
        CollectionAssert.AreEqual(lines.Select(line => line.Code).ToList(), engine.Lines.Select(line => line.Code).ToList());
    }

    [TestMethod]
    public void TheTravelLine_OffersTheNineCoveragesOfTheDraftInCatalogOrder()
    {
        CollectionAssert.AreEqual(CoverageCodes.ToList(), Travel().Coverages.Select(coverage => coverage.Code).ToList());
    }

    [TestMethod]
    public void RatesTheWorkedExample_TheRowsAndTheTotalOfTheModel()
    {
        PremiumSnapshot snapshot = Engine().Rate(WorkedExample(travellers: 1)).ShouldSucceed();

        CollectionAssert.AreEqual(
            new List<decimal> { 19.13m, 4.25m, 5.31m },
            snapshot.Rows.Select(row => row.Premium).ToList());
        Assert.AreEqual(28.69m, snapshot.Rows.Sum(row => row.Premium));
        Assert.AreEqual(50.00m, snapshot.Net);
        Assert.AreEqual(21.31m, snapshot.Adjustments.Single(adjustment => adjustment.Code == "MIN_PREMIUM").Amount);
        Assert.AreEqual(10.00m, snapshot.Fees);
        Assert.AreEqual(60.00m, snapshot.Total);
        Assert.IsTrue(snapshot.MinimumPremiumApplied);
    }

    [TestMethod]
    public void RatesTwoTravellers_OneUnitPerInsuredPerson()
    {
        PremiumSnapshot snapshot = Engine().Rate(WorkedExample(travellers: 2)).ShouldSucceed();
        PremiumRow medical = snapshot.Rows.Single(row => row.CoverageCode == "TRV_MED");

        Assert.AreEqual(2m, medical.ExposureUnits);
        Assert.AreEqual(36.00m, medical.Base);
        Assert.AreEqual(36.34m, medical.Premium);
    }

    [TestMethod]
    public void RatesTheCancellation_AsAPercentageOfTheCostOfTheTrip()
    {
        RatingRequest request = WorkedExample(travellers: 1) with
        {
            Coverages =
            [
                Select("TRV_MED", "MED_100", Person(100000m), FixedDeductible(50m)),
                Select("TRV_EVAC", "EVAC_500", Person(500000m)),
                Select("TRV_CANCEL", "CANCEL_TRIP_COST", SumInsured(2600m)),
            ],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();
        PremiumRow cancellation = snapshot.Rows.Single(row => row.CoverageCode == "TRV_CANCEL");

        Assert.AreEqual(RateType.PercentOfExposure, cancellation.RateType);
        Assert.AreEqual(4.5m, cancellation.RateValue);
        Assert.AreEqual(1m, cancellation.ExposureUnits);
        Assert.AreEqual(117.00m, cancellation.Base);
        Assert.AreEqual(99.45m, cancellation.Premium);
    }

    [TestMethod]
    public void RatesEveryCoverageOfTheTravelLine_EachPricedByItsOwnFactors()
    {
        RatingRequest request = WorkedExample(travellers: 1) with
        {
            Coverages =
            [
                Select("TRV_MED", "MED_100", Person(100000m), FixedDeductible(50m)),
                Select("TRV_EVAC", "EVAC_500", Person(500000m)),
                Select("TRV_CANCEL", "CANCEL_TRIP_COST", SumInsured(2600m)),
                Select("TRV_INTERRUPT", "INTERRUPT_TRIP_COST", SumInsured(2600m)),
                Select("TRV_BAGGAGE", "BAG_2", Person(2000m), FixedDeductible(50m)),
                Select("TRV_BAG_DELAY", "BAG_DELAY_300", Occurrence(300m)),
                Select("TRV_DELAY", "DELAY_150", Day(150m), WaitingDaysDeductible(6m)),
                SelectPolicy("TRV_LIAB", "LIAB_100", Occurrence(100000m)),
                Select("TRV_AD_D", "AD_D_50", Person(50000m)),
            ],
        };

        PremiumSnapshot snapshot = Engine().Rate(request).ShouldSucceed();

        CollectionAssert.AreEqual(CoverageCodes.ToList(), snapshot.Rows.Select(row => row.CoverageCode).ToList());
        Assert.IsTrue(snapshot.Rows.All(row => row.Premium > 0m), "Every coverage of the line carries a premium.");
        Assert.AreEqual(snapshot.Rows.Sum(row => row.Premium), snapshot.Net);
        Assert.IsFalse(snapshot.MinimumPremiumApplied);
    }

    [TestMethod]
    public void TheCoreOfTheLine_IsAPairOfCoveragesInOneRequirement()
    {
        LineDefinition travel = Travel();
        CoverageRequirement requirement = travel.Requirements.Single();

        Assert.AreEqual("TRV_CORE", requirement.Code);
        CollectionAssert.AreEqual(
            new List<string> { "TRV_MED + TRV_EVAC" },
            requirement.Alternatives.Select(alternative => string.Join(" + ", alternative)).ToList());

        Assert.IsFalse(travel.FindCoverage("TRV_MED")!.Mandatory);
        Assert.IsFalse(travel.FindCoverage("TRV_EVAC")!.Mandatory);
    }

    [TestMethod]
    public void ThePlan_IsAQuestionOfTheLine()
    {
        LineDefinition travel = Travel();
        FactorDefinition plan = travel.Factors.Single(factor => factor.Code == "TRV_PLAN");

        Assert.AreEqual("Q_TRV_PLAN", plan.Source);
        QuestionDefinition question = travel.FindQuestion("Q_TRV_PLAN")
            ?? throw new AssertFailedException("The line asks for the plan.");
        CollectionAssert.AreEqual(
            new List<string> { "PLAN_BASIC", "PLAN_STANDARD", "PLAN_PLUS" },
            question.Options.ToList());
    }

    [TestMethod]
    public void ALongTrip_IsReferredFromTheDayAfterTheLongestBand()
    {
        LineDefinition travel = Travel();

        Assert.AreEqual("Q_TRV_DATES", travel.FindQuestion("Q_TRV_DATES")!.Code);
        Assert.AreEqual(91m, travel.FindQuestion("Q_TRV_DATES")!.Effects.Single(effect => effect.Kind == QuestionEffectKind.Refer).MinimumValue);
        Assert.AreEqual(91m, travel.Factors.Single(factor => factor.Code == "TRV_DURATION").Bands.Max(band => band.Max) ?? 0m);
    }

    [TestMethod]
    public void EveryQuestionAndFactor_ReferencesOnlyWhatTheLineDeclares()
    {
        LineDefinition travel = Travel();

        foreach (QuestionDefinition question in travel.Questions)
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
                        Assert.IsTrue(travel.Factors.Any(factor => factor.Code == effect.Target),
                            $"{question.Code} names the factor {effect.Target}, which the line does not declare.");
                        break;
                    case QuestionEffectKind.RequireCoverage:
                        Assert.IsNotNull(travel.FindCoverage(effect.Target!),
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

        foreach (FactorDefinition factor in travel.Factors)
        {
            Assert.IsTrue(factor.AppliesTo.Count > 0, $"{factor.Code} prices no coverage.");
            Assert.IsTrue(factor.AppliesTo.All(code => code == "*" || travel.FindCoverage(code) is not null),
                $"{factor.Code} prices a coverage the line does not offer.");

            if (travel.FindQuestion(factor.Source) is not { } source)
            {
                continue;
            }

            Assert.IsTrue(
                source.Effects.Any(effect => effect.Kind == QuestionEffectKind.Factor && effect.Target == factor.Code),
                $"{factor.Code} reads {source.Code}, but that question does not name it.");
            Assert.IsTrue(
                factor.Kind == FactorKind.Choice
                    ? source.AnswerType is AnswerType.Choice or AnswerType.CountryList
                    : source.AnswerType is AnswerType.WholeNumber or AnswerType.DateRange or AnswerType.PartyList,
                $"{factor.Code} reads {source.Code} as {factor.Kind}, which its answer does not give.");
        }
    }

    [TestMethod]
    public void TheFactorsOfTheLine_LeaveNoGapAndNoOverlap()
    {
        LineDefinition travel = Travel();

        foreach (FactorDefinition factor in travel.Factors.Where(factor => factor.Kind == FactorKind.Range))
        {
            FactorBand[] ordered = [.. factor.Bands.OrderBy(band => band.Min ?? decimal.MinValue)];
            for (int index = 1; index < ordered.Length; index++)
            {
                Assert.AreEqual(ordered[index - 1].Max, ordered[index].Min,
                    $"{factor.Code} leaves a gap or an overlap at {ordered[index].Key}.");
            }
        }
    }

    private static LineDefinition Travel() =>
        new MockLineCatalog().Lines.Single(line => string.Equals(line.Code, "LOB_TRAVEL", StringComparison.Ordinal));

    private static RatingEngine Engine() => RatingEngine.Create(new MockLineCatalog().Lines).ShouldSucceed();

    /// <summary>
    /// The example of docs/rating-model-v1.md §6: one or two travellers of 41, ten days in Spain, the
    /// standard plan, a trip that costs 2,600, medical 100,000 with a deductible of 50, liability 100,000 and
    /// accidental death 50,000.
    /// </summary>
    private static RatingRequest WorkedExample(int travellers) => new()
    {
        LobCode = "LOB_TRAVEL",
        CatalogVersion = 1,
        Objects =
        [
            new Trip
            {
                ObjectId = TripId,
                TripCost = 2600m,
                DestinationCountries = ["ES"],
                StartDate = new DateOnly(2027, 5, 1),
                EndDate = new DateOnly(2027, 5, 10),
                TripType = TripType.OneTrip,
                Activities = SportLevel.None,
                TravellerPartyIds = travellers == 1 ? [TravellerId] : [TravellerId, SecondTravellerId],
            },
        ],
        Coverages =
        [
            Select("TRV_MED", "MED_100", Person(100000m), FixedDeductible(50m), travellers),
            SelectPolicy("TRV_LIAB", "LIAB_100", Occurrence(100000m)),
            Select("TRV_AD_D", "AD_D_50", Person(50000m), deductible: null, travellers),
        ],
    };

    /// <summary>
    /// The risk of the example: the European Union (0.85) for ten days (1.25), the oldest traveller 41
    /// (1.00), the standard plan (1.00), a single trip of one traveller (1.00), no active sport (1.00) and the
    /// standard pre-existing conditions exclusion (1.00).
    /// </summary>
    private static Dictionary<string, FactorValue> Risk(int travellers) => new(StringComparer.Ordinal)
    {
        ["Q_TRV_DESTINATION"] = FactorValue.FromChoice("Z1_EU"),
        ["Q_TRV_DATES"] = FactorValue.FromNumber(10m),
        ["Q_TRV_TRAVELLERS"] = FactorValue.FromNumber(41m),
        ["Q_TRV_PLAN"] = FactorValue.FromChoice("PLAN_STANDARD"),
        ["trip.travellers.count"] = FactorValue.FromNumber(travellers),
        ["trip.tripType"] = FactorValue.FromChoice("TRIP_SINGLE"),
        ["Q_TRV_ACTIVITIES"] = FactorValue.FromChoice("SPORT_NO"),
        ["Q_TRV_PREEXISTING"] = FactorValue.FromChoice("PREEX_STANDARD"),
    };

    private static CoverageSelection Select(
        string coverageCode,
        string limitSetKey,
        Limit limit,
        Deductible? deductible = null,
        int travellers = 1) => new()
        {
            CoverageCode = coverageCode,
            ObjectId = TripId,
            LimitSetKey = limitSetKey,
            Deductible = deductible,
            Limits = [limit],
            FactorValues = Risk(travellers),
        };

    private static CoverageSelection SelectPolicy(string coverageCode, string limitSetKey, Limit limit) => new()
    {
        CoverageCode = coverageCode,
        LimitSetKey = limitSetKey,
        Limits = [limit],
        FactorValues = Risk(travellers: 1),
    };

    private static Limit Person(decimal amount) => new(LimitScope.PerPerson, amount);

    private static Limit Occurrence(decimal amount) => new(LimitScope.PerOccurrence, amount);

    private static Limit Day(decimal amount) => new(LimitScope.PerDay, amount);

    private static Limit SumInsured(decimal amount) => new(LimitScope.SumInsured, amount);

    private static Deductible FixedDeductible(decimal amount) => new(DeductibleType.Fixed, amount, DeductibleBasis.PerClaim);

    private static Deductible WaitingDaysDeductible(decimal days) =>
        new(DeductibleType.WaitingDays, days, DeductibleBasis.PerEvent);
}
