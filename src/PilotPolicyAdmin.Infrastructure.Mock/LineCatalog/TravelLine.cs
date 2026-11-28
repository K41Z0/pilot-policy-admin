using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using static PilotPolicyAdmin.Infrastructure.Mock.LineCatalog.LineParts;

namespace PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;

/// <summary>
/// The travel line: nine coverages, eight rating factors and ten underwriting questions
/// (ARCHITECTURE.md §5.1, docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// <para>
/// The configuration follows the line draft of the analysis: coverages, limit options, factor bands and
/// questions are its data; the rates, multipliers and thresholds are pilot placeholders, not market rates.
/// Everything the engine reads is here and nothing about travel is in the engine, so a tariff change is an
/// edit of this file and a bump of <see cref="LineDefinition.CatalogVersion"/>.
/// </para>
/// <para>
/// The core of the product — emergency medical expenses and evacuation — is a
/// <see cref="CoverageRequirement"/> of one alternative, the pair, rather than two
/// <see cref="CoverageDefinition.Mandatory"/> flags. Both are always sold together, which a requirement
/// states exactly; a mandatory flag would also refuse to price a request that carries neither, which is how
/// docs/rating-model-v1.md §6 prices the three coverages of its travel example. The policy rules enforce the
/// pair before a policy can be bound.
/// </para>
/// <para>
/// Six items of the draft are configuration only after a correction, and the corrections are named rather
/// than hidden:
/// </para>
/// <list type="bullet">
/// <item>
/// The assistance benefit is not a coverage. Its published rate is zero and it carries no limit — it is part
/// of what the product includes, not a risk priced per policy — and a policy requires a limit on every
/// coverage it carries. It returns as a benefit of the product, beside the coverages rather than among them.
/// </item>
/// <item>
/// The plan is asked as a question of the line. The draft prices the plan from a plan code of the policy,
/// and a policy of this model carries no plan code; a question is the surface the wizard answers and the
/// rating request already reads.
/// </item>
/// <item>
/// The pre-existing conditions question asks for the waiver, as a choice, because that is what the factor
/// prices: <c>PREEX_WAIVED</c> loads the premium, the standard exclusion does not. A yes-or-no health
/// declaration cannot say which of the two the policy bought.
/// </item>
/// <item>
/// The percentage rates are published as percentages, <c>4.5</c> and <c>1.5</c>, not as the fractions the
/// draft carries. A rate of <see cref="RateType.PercentOfExposure"/> is a percentage the engine divides by
/// one hundred (docs/rating-model-v1.md §2), and the draft's <c>0.045</c> would price a trip of 2,600 at
/// 1.17 instead of the 117.00 the model publishes.
/// </item>
/// <item>
/// The country of residence is not asked. It is the country of the address of the named insured, which the
/// policy already carries; a second question would be a second truth about the same fact.
/// </item>
/// <item>
/// Accidental death and dismemberment is a coverage of the trip rather than of the policy as a whole. Its
/// basis counts one unit per insured traveller, and the engine counts the travellers of the object the
/// selection names, so a benefit priced per person belongs to the trip that carries those persons.
/// </item>
/// </list>
/// <para>
/// Three factors read an answer that is not a key: the zone is derived from the list of destination
/// countries as the highest zone it names, the duration from the days of the trip, and the age band from the
/// oldest traveller. The engine reads one value per source, so deriving it is the application's knowledge
/// and the source names stay as the draft wrote them. The duration band stops at 90 days because a longer
/// trip is referred, not priced, and the referral fires from 91 days — "longer than 90" exactly.
/// </para>
/// </remarks>
internal static class TravelLine
{
    private const string TripDuration = "underwriting.trip_duration";
    private const string TravellerAge = "underwriting.traveller_age";
    private const string ExtremeSports = "underwriting.extreme_sports";
    private const string WorkAbroad = "underwriting.work_abroad";
    private const string Migration = "underwriting.migration";
    private const string Cruise = "underwriting.cruise";
    private const string LossHistory = "underwriting.loss_history";

    /// <summary>The coverages priced by the length of the trip.</summary>
    private static readonly string[] DurationPriced =
    [
        "TRV_MED", "TRV_EVAC", "TRV_BAGGAGE", "TRV_BAG_DELAY", "TRV_DELAY", "TRV_AD_D", "TRV_LIAB",
    ];

    /// <summary>The coverages priced per insured traveller, which is where the party count matters.</summary>
    private static readonly string[] TravellerPriced =
    [
        "TRV_MED", "TRV_EVAC", "TRV_BAGGAGE", "TRV_BAG_DELAY", "TRV_DELAY", "TRV_AD_D",
    ];

    /// <summary>The coverages priced by the activity the trip includes.</summary>
    private static readonly string[] ActivityPriced = ["TRV_MED", "TRV_EVAC", "TRV_AD_D"];

    /// <summary>The coverages priced by the choice of the pre-existing conditions waiver.</summary>
    private static readonly string[] WaiverPriced = ["TRV_MED", "TRV_CANCEL", "TRV_INTERRUPT"];

    /// <summary>Every coverage of the line.</summary>
    private static readonly string[] EveryCoverage = ["*"];

    /// <summary>
    /// The line, as the catalog publishes it. Built once: the records are immutable, so every reader of the
    /// catalog shares the same instance and the same catalog version.
    /// </summary>
    internal static LineDefinition Definition { get; } = new()
    {
        Code = "LOB_TRAVEL",
        Name = "Travel",
        SubjectType = InsuredObjectType.Trip,
        Currency = "EUR",
        CatalogVersion = 1,
        Coverages =
        [
            new CoverageDefinition
            {
                Code = "TRV_MED",
                Label = "Emergency medical expenses",
                Category = CoverageCategory.Medical,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerPersonTrip,
                Rate = new Rate(RateType.Flat, 18m),
                LimitSets =
                [
                    Person("MED_30", "30 000 per person", 30000m, 0.8500m),
                    Person("MED_100", "100 000 per person", 100000m, 1.0000m),
                    Person("MED_250", "250 000 per person", 250000m, 1.2500m),
                ],
                Deductibles =
                [
                    FixedDeductible(0m, 1.2500m),
                    FixedDeductible(50m, 1.0000m),
                    FixedDeductible(100m, 0.9000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "TRV_EVAC",
                Label = "Medical evacuation and repatriation",
                Category = CoverageCategory.Medical,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerPersonTrip,
                Rate = new Rate(RateType.Flat, 10m),
                LimitSets =
                [
                    Person("EVAC_100", "100 000 per person", 100000m, 0.9000m),
                    Person("EVAC_500", "500 000 per person", 500000m, 1.0000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "TRV_CANCEL",
                Label = "Trip cancellation",
                Category = CoverageCategory.Financial,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerTrip,
                Rate = new Rate(RateType.PercentOfExposure, 4.5m, "trip.cost"),
                LimitSets = [InsuredValue("CANCEL_TRIP_COST", "The cost of the trip")],
            },
            new CoverageDefinition
            {
                Code = "TRV_INTERRUPT",
                Label = "Trip interruption",
                Category = CoverageCategory.Financial,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerTrip,
                Rate = new Rate(RateType.PercentOfExposure, 1.5m, "trip.cost"),
                LimitSets = [InsuredValue("INTERRUPT_TRIP_COST", "The cost of the trip")],
            },
            new CoverageDefinition
            {
                Code = "TRV_BAGGAGE",
                Label = "Baggage and personal effects",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerPersonTrip,
                Rate = new Rate(RateType.Flat, 6m),
                LimitSets =
                [
                    Person("BAG_1", "1 000 per person", 1000m, 0.8000m),
                    Person("BAG_2", "2 000 per person", 2000m, 1.0000m),
                    Person("BAG_3", "3 000 per person", 3000m, 1.3000m),
                ],
                Deductibles =
                [
                    FixedDeductible(0m, 1.1000m),
                    FixedDeductible(50m, 1.0000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "TRV_BAG_DELAY",
                Label = "Baggage delay",
                Category = CoverageCategory.Financial,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerPersonTrip,
                Rate = new Rate(RateType.Flat, 3m),
                LimitSets =
                [
                    Occurrence("BAG_DELAY_300", "300 per occurrence", 300m, 1.0000m),
                    Occurrence("BAG_DELAY_600", "600 per occurrence", 600m, 1.2500m),
                ],
            },
            new CoverageDefinition
            {
                Code = "TRV_DELAY",
                Label = "Travel delay",
                Category = CoverageCategory.Financial,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerPersonTrip,
                Rate = new Rate(RateType.Flat, 3m),
                LimitSets =
                [
                    Day("DELAY_150", "150 per day", 150m, 1.0000m),
                    Day("DELAY_300", "300 per day", 300m, 1.2000m),
                ],
                Deductibles =
                [
                    WaitingDaysDeductible(6m, 1.0000m),
                    WaitingDaysDeductible(12m, 0.8500m),
                ],
            },
            new CoverageDefinition
            {
                Code = "TRV_LIAB",
                Label = "Personal liability abroad",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerPolicy,
                Basis = ExposureBasis.FlatPolicy,
                Rate = new Rate(RateType.Flat, 4m),
                LimitSets =
                [
                    Occurrence("LIAB_100", "100 000 per occurrence", 100000m, 1.0000m),
                    Occurrence("LIAB_300", "300 000 per occurrence", 300000m, 1.2000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "TRV_AD_D",
                Label = "Accidental death and dismemberment",
                Category = CoverageCategory.Medical,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerPersonTrip,
                Rate = new Rate(RateType.Flat, 5m),
                LimitSets =
                [
                    Person("AD_D_25", "25 000 per person", 25000m, 0.8000m),
                    Person("AD_D_50", "50 000 per person", 50000m, 1.0000m),
                    Person("AD_D_100", "100 000 per person", 100000m, 1.3000m),
                ],
            },
        ],
        Requirements =
        [
            // The core is medical expenses and evacuation together, always sold as one (docs/policy-rules.md §3).
            new CoverageRequirement("TRV_CORE", [["TRV_MED", "TRV_EVAC"]]),
        ],
        Factors =
        [
            Choice("TRV_DEST_ZONE", "Zone of the destination", "Q_TRV_DESTINATION", EveryCoverage,
                ("Z1_EU", "The European Union and the European Economic Area", 0.8500m),
                ("Z2_EUROPE", "Europe outside the European Union", 1.0000m),
                ("Z3_NA_JP_AU", "The United States, Canada, Japan and Australia", 1.3000m),
                ("Z4_WORLD", "Other countries", 1.5500m),
                ("Z5_HIGH_RISK", "Countries of elevated risk", 2.0000m)),
            Range("TRV_DURATION", "Duration of the trip in days", "Q_TRV_DATES", DurationPriced,
                ("DUR_1_7", "1 to 7 days", 1m, 8m, 1.0000m),
                ("DUR_8_14", "8 to 14 days", 8m, 15m, 1.2500m),
                ("DUR_15_30", "15 to 30 days", 15m, 31m, 1.5500m),
                ("DUR_31_90", "31 to 90 days", 31m, 91m, 2.1000m)),
            Range("TRV_AGE_BAND", "Age of the oldest traveller", "Q_TRV_TRAVELLERS", EveryCoverage,
                ("TA_LT18", "Under 18", 0m, 18m, 0.7000m),
                ("TA_18_35", "18 to 35", 18m, 36m, 0.9000m),
                ("TA_36_60", "36 to 60", 36m, 61m, 1.0000m),
                ("TA_61_70", "61 to 70", 61m, 71m, 1.3500m),
                ("TA_71_75", "71 to 75", 71m, 76m, 1.7500m),
                ("TA_76P", "76 and older", 76m, null, 2.2000m)),
            Choice("TRV_PLAN", "Plan of the cover", "Q_TRV_PLAN", EveryCoverage,
                ("PLAN_BASIC", "Basic", 0.8000m),
                ("PLAN_STANDARD", "Standard", 1.0000m),
                ("PLAN_PLUS", "Plus", 1.2500m)),
            Range("TRV_TRAVELLERS", "Insured travellers on the trip", "trip.travellers.count", TravellerPriced,
                ("TC_1", "One traveller", 1m, 2m, 1.0000m),
                ("TC_2", "Two travellers", 2m, 3m, 0.9500m),
                ("TC_3P", "Three travellers and more", 3m, null, 0.9000m)),
            Choice("TRV_TRIP_TYPE", "Single trip or annual cover", "trip.tripType", EveryCoverage,
                ("TRIP_SINGLE", "One trip", 1.0000m),
                ("TRIP_ANNUAL", "Annual cover of several trips", 2.6000m)),
            Choice("TRV_SPORTS", "Active holidays and sport", "Q_TRV_ACTIVITIES", ActivityPriced,
                ("SPORT_YES", "Active holidays, winter sports included", 1.1500m),
                ("SPORT_EXTREME", "Extreme sports", 1.6000m),
                ("SPORT_NO", "None", 1.0000m)),
            Choice("TRV_PREEX_WAIVER", "Waiver of the pre-existing conditions exclusion", "Q_TRV_PREEXISTING", WaiverPriced,
                ("PREEX_WAIVED", "The exclusion is waived", 1.2000m),
                ("PREEX_STANDARD", "The standard exclusion applies", 1.0000m)),
        ],
        Questions =
        [
            new QuestionDefinition
            {
                Code = "Q_TRV_DESTINATION",
                Label = "Which countries does the trip visit?",
                Version = 1,
                AnswerType = AnswerType.CountryList,
                RequiredFrom = PolicyStatus.Quote,
                Effects = [FactorEffect("TRV_DEST_ZONE")],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_DATES",
                Label = "On which days does the trip take place?",
                Version = 1,
                AnswerType = AnswerType.DateRange,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    FactorEffect("TRV_DURATION"),
                    ReferFrom(91m, TripDuration),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_TRIP_COST",
                Label = "What is the full cost of the trip?",
                Version = 1,
                AnswerType = AnswerType.Money,
                RequiredFrom = PolicyStatus.Quote,
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_TRAVELLERS",
                Label = "Who travels, and when were they born?",
                Version = 1,
                AnswerType = AnswerType.PartyList,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    FactorEffect("TRV_AGE_BAND"),
                    FactorEffect("TRV_TRAVELLERS"),
                    ReferFrom(76m, TravellerAge),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_PLAN",
                Label = "Which plan of cover?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["PLAN_BASIC", "PLAN_STANDARD", "PLAN_PLUS"],
                Effects = [FactorEffect("TRV_PLAN")],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_PREEXISTING",
                Label = "Is the pre-existing conditions exclusion waived?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Bound,
                Options = ["PREEX_WAIVED", "PREEX_STANDARD"],
                Effects = [FactorEffect("TRV_PREEX_WAIVER")],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_ACTIVITIES",
                Label = "Does the trip include active or extreme sport?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["SPORT_NO", "SPORT_YES", "SPORT_EXTREME"],
                Effects =
                [
                    FactorEffect("TRV_SPORTS"),
                    Refer("SPORT_EXTREME", ExtremeSports),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_PURPOSE",
                Label = "What is the purpose of the trip?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["TOURISM", "BUSINESS", "STUDY", "WORK", "MIGRATION"],
                Effects =
                [
                    Refuse("WORK", WorkAbroad),
                    Refuse("MIGRATION", Migration),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_CRUISE",
                Label = "Does the trip include a cruise?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Bound,
                Effects = [Refer("true", Cruise)],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_PRIOR_CLAIMS",
                Label = "Were there travel claims in the last three years?",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Bound,
                Effects = [ReferFrom(2m, LossHistory)],
            },
        ],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy issue fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };
}
