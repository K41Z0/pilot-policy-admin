using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using static PilotPolicyAdmin.Infrastructure.Mock.LineCatalog.LineParts;

namespace PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;

/// <summary>
/// The homeowners line: nine coverages, twelve rating factors and fourteen underwriting questions
/// (ARCHITECTURE.md §5.1, docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// <para>
/// The configuration follows the line draft of the analysis: coverages, limit options, factor bands and
/// questions are its data; the rates, multipliers and thresholds are pilot placeholders, not market rates.
/// Everything the engine reads is here and nothing about homeowners is in the engine, so a tariff change is
/// an edit of this file and a bump of <see cref="LineDefinition.CatalogVersion"/>.
/// </para>
/// <para>
/// Three items of the draft are not configuration, and leaving them out is a correction rather than a
/// refusal of the line:
/// </para>
/// <list type="bullet">
/// <item>
/// Scheduled personal property is not offered. Its price is a per-mille of the value of each scheduled item,
/// and the rating model prices one insured value per coverage — the value of the object — so a per-item rate
/// has no amount to be applied to. The endorsement returns when the model carries a per-item exposure.
/// </item>
/// <item>
/// The wind and storm deductible is not a factor. Its source in the draft is an attribute of the coverage
/// that the policy model does not carry, so a factor reading it would have no value to band and would refuse
/// every quote that selects the dwelling. It belongs to the policy document before it belongs to a tariff.
/// </item>
/// <item>
/// A tenant of a dwelling is referred, not quoted a renters form: coverage A is mandatory for the line, and
/// a renters form would be a form of its own rather than the same coverages with fewer of them.
/// </item>
/// </list>
/// <para>
/// Three choices read the draft's yes-or-no questions as choices with a <c>YES</c> and a <c>NO</c> answer —
/// leak protection, pool, fuel tank. A factor of named bands needs a named answer to band, which is what the
/// auto line and this one ask of every question that prices a coverage.
/// </para>
/// <para>
/// Ranges are half-open, <c>[Min, Max)</c>, as the loader requires: a dwelling built in 1950 is in the
/// second year-built band, a protection class of 4 in the second class band, a roof of 15 years in the third
/// roof band.
/// </para>
/// <para>
/// The co-insurance factor bands the ratio of the sum insured to the replacement cost, which the object
/// carries as a number, and the catalog publishes three steps of it. The engine bands a key or a number, so
/// the application maps the ratio to the step — the wizard offers the three published ratios as the answer,
/// and the object records the percentage the insured chose.
/// </para>
/// </remarks>
internal static class PropertyLine
{
    private const string RentersForm = "underwriting.renters_form";
    private const string SeasonalHome = "underwriting.seasonal_home";
    private const string RoofAge = "underwriting.roof_age";
    private const string KnownDamage = "underwriting.known_damage";
    private const string BusinessAtHome = "underwriting.business_at_home";
    private const string FloodZone = "underwriting.flood_zone";
    private const string LossHistory = "underwriting.loss_history";
    private const string PriorDecline = "underwriting.prior_decline";

    /// <summary>The coverages of the building, priced by its construction, age, roof and protection class.</summary>
    private static readonly string[] BuildingPriced =
    [
        "PROP_A", "PROP_B", "PROP_C", "PROP_D", "PROP_EARTHQUAKE",
    ];

    /// <summary>The coverages priced by the construction and the year the dwelling was built.</summary>
    private static readonly string[] AgePriced = ["PROP_A", "PROP_B", "PROP_C", "PROP_D"];

    /// <summary>The coverages priced by the roof.</summary>
    private static readonly string[] RoofPriced = ["PROP_A", "PROP_B", "PROP_WATER_BACKUP"];

    /// <summary>The coverages priced by the fire protection class of the territory.</summary>
    private static readonly string[] ProtectionPriced = ["PROP_A", "PROP_B", "PROP_C"];

    /// <summary>The coverages priced by the burglar alarm.</summary>
    private static readonly string[] AlarmPriced = ["PROP_A", "PROP_B", "PROP_C", "PROP_WATER_BACKUP"];

    /// <summary>The coverages priced by the leak protection of the dwelling.</summary>
    private static readonly string[] LeakPriced = ["PROP_A", "PROP_C", "PROP_WATER_BACKUP"];

    /// <summary>The coverages priced by a pool on the site, which are the liability covers of the home.</summary>
    private static readonly string[] PoolPriced = ["PROP_B", "PROP_E", "PROP_F"];

    /// <summary>The coverages priced by a fuel tank on the site.</summary>
    private static readonly string[] TankPriced = ["PROP_A", "PROP_B"];

    /// <summary>The coverages priced by the ratio of the sum insured to the replacement cost.</summary>
    private static readonly string[] CoinsurancePriced = ["PROP_A", "PROP_B", "PROP_C"];

    /// <summary>Every coverage of the line.</summary>
    private static readonly string[] EveryCoverage = ["*"];

    /// <summary>The base deductible of the policy, chosen once and carried by A, B, C and D alike.</summary>
    private const string BaseDeductible = "BASE_DEDUCTIBLE";

    /// <summary>
    /// The line, as the catalog publishes it. Built once: the records are immutable, so every reader of the
    /// catalog shares the same instance and the same catalog version.
    /// </summary>
    internal static LineDefinition Definition { get; } = new()
    {
        Code = "LOB_PROPERTY",
        Name = "Homeowners",
        SubjectType = InsuredObjectType.PropertyLocation,
        Currency = "EUR",
        CatalogVersion = 1,
        Coverages =
        [
            new CoverageDefinition
            {
                Code = "PROP_A",
                Label = "Coverage A - Dwelling",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerLocationYear,
                Rate = new Rate(RateType.PerMille, 1.10m, "location.sumInsured"),
                LimitSets = [InsuredValue("A_SUM", "Replacement cost of the dwelling")],
                Deductibles =
                [
                    GroupedDeductible(BaseDeductible, 150m, 1.0000m),
                    GroupedDeductible(BaseDeductible, 300m, 0.9300m),
                    GroupedDeductible(BaseDeductible, 500m, 0.8600m),
                    GroupedDeductible(BaseDeductible, 1000m, 0.7800m),
                ],
                Mandatory = true,
            },
            new CoverageDefinition
            {
                Code = "PROP_B",
                Label = "Coverage B - Other structures",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerLocationYear,
                Rate = new Rate(RateType.PerMille, 0.90m),
                LimitSets =
                [
                    DerivedValue("B_10", "Ten per cent of coverage A", "PROP_A", 10m, 1.0000m),
                    DerivedValue("B_20", "Twenty per cent of coverage A", "PROP_A", 20m, 1.3500m),
                ],
                Deductibles =
                [
                    GroupedDeductible(BaseDeductible, 150m, 1.0000m),
                    GroupedDeductible(BaseDeductible, 300m, 0.9300m),
                    GroupedDeductible(BaseDeductible, 500m, 0.8600m),
                    GroupedDeductible(BaseDeductible, 1000m, 0.7800m),
                ],
            },
            new CoverageDefinition
            {
                Code = "PROP_C",
                Label = "Coverage C - Personal property",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerLocationYear,
                Rate = new Rate(RateType.PerMille, 2.20m),
                LimitSets =
                [
                    DerivedValue("C_50", "Fifty per cent of coverage A", "PROP_A", 50m, 1.0000m),
                    DerivedValue("C_70", "Seventy per cent of coverage A", "PROP_A", 70m, 1.3000m),
                ],
                Deductibles =
                [
                    GroupedDeductible(BaseDeductible, 150m, 1.0000m),
                    GroupedDeductible(BaseDeductible, 300m, 0.9300m),
                    GroupedDeductible(BaseDeductible, 500m, 0.8600m),
                    GroupedDeductible(BaseDeductible, 1000m, 0.7800m),
                ],
            },
            new CoverageDefinition
            {
                Code = "PROP_D",
                Label = "Coverage D - Loss of use",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerLocationYear,
                Rate = new Rate(RateType.PerMille, 0.80m),
                LimitSets = [DerivedValue("D_20", "Twenty per cent of coverage A", "PROP_A", 20m, 1.0000m)],
                Deductibles =
                [
                    GroupedDeductible(BaseDeductible, 150m, 1.0000m),
                    GroupedDeductible(BaseDeductible, 300m, 0.9300m),
                    GroupedDeductible(BaseDeductible, 500m, 0.8600m),
                    GroupedDeductible(BaseDeductible, 1000m, 0.7800m),
                ],
            },
            new CoverageDefinition
            {
                Code = "PROP_E",
                Label = "Coverage E - Personal liability",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerPolicy,
                Basis = ExposureBasis.FlatPolicy,
                Rate = new Rate(RateType.Flat, 25m),
                LimitSets =
                [
                    Occurrence("E_100", "100 000 per occurrence", 100000m, 0.8500m),
                    Occurrence("E_300", "300 000 per occurrence", 300000m, 1.0000m),
                    Occurrence("E_500", "500 000 per occurrence", 500000m, 1.1500m),
                ],
                Mandatory = true,
            },
            new CoverageDefinition
            {
                Code = "PROP_F",
                Label = "Coverage F - Medical payments to others",
                Category = CoverageCategory.Medical,
                Scope = CoverageScope.PerPolicy,
                Basis = ExposureBasis.FlatPolicy,
                Rate = new Rate(RateType.Flat, 8m),
                LimitSets =
                [
                    Person("F_1", "1 000 per person", 1000m, 0.8000m),
                    Person("F_3", "3 000 per person", 3000m, 1.0000m),
                    Person("F_5", "5 000 per person", 5000m, 1.2000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "PROP_WATER_BACKUP",
                Label = "Water backup of sewers and drains",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.FlatPolicy,
                Rate = new Rate(RateType.Flat, 15m),
                LimitSets =
                [
                    Occurrence("WB_5", "5 000 per occurrence", 5000m, 1.0000m),
                    Occurrence("WB_10", "10 000 per occurrence", 10000m, 1.4000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "PROP_EARTHQUAKE",
                Label = "Earthquake",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerLocationYear,
                Rate = new Rate(RateType.PerMille, 0.15m),
                LimitSets = [DerivedValue("EQ_A", "The limit of coverage A", "PROP_A", 100m, 1.0000m)],
                Deductibles =
                [
                    PercentDeductible(5m, 1.0000m),
                    PercentDeductible(10m, 0.8500m),
                ],
            },
            new CoverageDefinition
            {
                Code = "PROP_IDENTITY_FRAUD",
                Label = "Identity fraud expense",
                Category = CoverageCategory.Assistance,
                Scope = CoverageScope.PerPolicy,
                Basis = ExposureBasis.FlatPolicy,
                Rate = new Rate(RateType.Flat, 10m),
                LimitSets = [Occurrence("ID_15", "15 000 per occurrence", 15000m, 1.0000m)],
            },
        ],
        Factors =
        [
            Choice("PROP_CONSTRUCTION", "Construction of the dwelling", "Q_PROP_CONSTRUCTION", BuildingPriced,
                ("MASONRY", "Stone, brick or concrete", 0.9500m),
                ("MIXED", "Mixed construction", 1.0500m),
                ("FRAME", "Timber frame", 1.1500m)),
            Range("PROP_YEAR_BUILT", "Year the dwelling was built", "Q_PROP_YEAR_BUILT", AgePriced,
                ("YB_LT1950", "Before 1950", 1800m, 1950m, 1.2000m),
                ("YB_1950_1990", "1950 to 1990", 1950m, 1991m, 1.0800m),
                ("YB_1991_2010", "1991 to 2010", 1991m, 2011m, 1.0000m),
                ("YB_2011P", "2011 and later", 2011m, null, 0.9200m)),
            Range("PROP_ROOF_AGE", "Age of the roof in years", "Q_PROP_ROOF", RoofPriced,
                ("ROOF_LT5", "Under 5 years", 0m, 5m, 0.9700m),
                ("ROOF_5_15", "5 to 14 years", 5m, 15m, 1.0000m),
                ("ROOF_15P", "15 years and older", 15m, null, 1.1200m)),
            Range("PROP_PROTECTION_CLASS", "Fire protection class of the territory", "location.protectionClass", ProtectionPriced,
                ("PC_1_3", "Class 1 to 3", 1m, 4m, 0.9000m),
                ("PC_4_6", "Class 4 to 6", 4m, 7m, 1.0000m),
                ("PC_7_8", "Class 7 to 8", 7m, 9m, 1.1000m),
                ("PC_9_10", "Class 9 to 10", 9m, 11m, 1.2500m)),
            Choice("PROP_OCCUPANCY", "Occupancy of the dwelling", "Q_PROP_OCCUPANCY", EveryCoverage,
                ("OWNER", "The owner lives there", 1.0000m),
                ("TENANT", "The insured is a tenant", 1.0000m)),
            Choice("PROP_USAGE", "Use of the dwelling", "Q_PROP_USAGE", EveryCoverage,
                ("PRIMARY", "Main home", 1.0000m),
                ("SECONDARY", "Second home", 1.1000m),
                ("SEASONAL", "Seasonal home", 1.1500m)),
            Choice("PROP_SECURITY", "Burglar alarm", "Q_PROP_ALARM", AlarmPriced,
                ("ALARM_MONITORED", "Monitored alarm", 0.9300m),
                ("ALARM_LOCAL", "Local siren", 0.9700m),
                ("ALARM_NONE", "No alarm", 1.0000m)),
            Choice("PROP_LEAK_PROTECTION", "Leak sensors or an automatic water shut-off", "Q_PROP_LEAK", LeakPriced,
                ("YES", "Leak sensors or shut-off fitted", 0.9600m),
                ("NO", "None", 1.0000m)),
            Range("PROP_CLAIMS_HISTORY", "Property claims in the last five years", "Q_PROP_PRIOR_CLAIMS", EveryCoverage,
                ("CL_0", "No claim", 0m, 1m, 0.9000m),
                ("CL_1", "One claim", 1m, 2m, 1.1000m),
                ("CL_2P", "Two claims and more", 2m, null, 1.3000m)),
            Choice("PROP_POOL", "Swimming pool on the site", "Q_PROP_POOL", PoolPriced,
                ("YES", "A pool on the site", 1.0800m),
                ("NO", "No pool", 1.0000m)),
            Choice("PROP_FUEL_TANK", "Fuel tank or gas installation on the site", "Q_PROP_FUEL_TANK", TankPriced,
                ("YES", "A tank or a gas installation", 1.0500m),
                ("NO", "None", 1.0000m)),
            Choice("PROP_COINSURANCE", "Sum insured as a share of the replacement cost", "location.insuranceToValuePercent", CoinsurancePriced,
                ("COIN_80", "80 per cent", 1.0300m),
                ("COIN_90", "90 per cent", 1.0000m),
                ("COIN_100", "100 per cent", 0.9700m)),
        ],
        Questions =
        [
            new QuestionDefinition
            {
                Code = "Q_PROP_OCCUPANCY",
                Label = "Does the insured own the dwelling and live in it?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["OWNER", "TENANT"],
                Effects =
                [
                    FactorEffect("PROP_OCCUPANCY"),
                    Refer("TENANT", RentersForm),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_USAGE",
                Label = "How is the dwelling used?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["PRIMARY", "SECONDARY", "SEASONAL"],
                Effects =
                [
                    FactorEffect("PROP_USAGE"),
                    Refer("SEASONAL", SeasonalHome),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_YEAR_BUILT",
                Label = "In which year was the dwelling built?",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                Effects = [FactorEffect("PROP_YEAR_BUILT")],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_CONSTRUCTION",
                Label = "What is the dwelling built of?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["MASONRY", "MIXED", "FRAME"],
                Effects = [FactorEffect("PROP_CONSTRUCTION")],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_ROOF",
                Label = "How old is the roof, in years?",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    FactorEffect("PROP_ROOF_AGE"),
                    ReferFrom(25m, RoofAge),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_LEAK",
                Label = "Are leak sensors or an automatic water shut-off installed?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Bound,
                Options = ["YES", "NO"],
                Effects = [FactorEffect("PROP_LEAK_PROTECTION")],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_KNOWN_LEAKS",
                Label = "Is there a known leak, damage or unfinished renovation?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Quote,
                Effects = [Refer("true", KnownDamage)],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_BUSINESS_ON_PREMISES",
                Label = "Is there a home business, client visits or stock kept on the premises?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Quote,
                Effects = [Refer("true", BusinessAtHome)],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_POOL",
                Label = "Is there a swimming pool on the site?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["YES", "NO"],
                Effects = [FactorEffect("PROP_POOL")],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_FUEL_TANK",
                Label = "Is there a fuel tank or a gas installation on the site?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["YES", "NO"],
                Effects = [FactorEffect("PROP_FUEL_TANK")],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_ALARM",
                Label = "Which burglar alarm is installed?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Bound,
                Options = ["ALARM_MONITORED", "ALARM_LOCAL", "ALARM_NONE"],
                Effects = [FactorEffect("PROP_SECURITY")],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_FLOOD_ZONE",
                Label = "Is the dwelling in a flood zone?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["NO", "YES", "UNKNOWN"],
                Effects =
                [
                    Refer("YES", FloodZone),
                    Refer("UNKNOWN", FloodZone),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_PRIOR_CLAIMS",
                Label = "How many property claims were there in the last five years?",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    FactorEffect("PROP_CLAIMS_HISTORY"),
                    ReferFrom(3m, LossHistory),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_PROP_PRIOR_DECLINE",
                Label = "Was cover refused or cancelled by an insurer in the last three years?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Bound,
                Effects = [Refer("true", PriorDecline)],
            },
        ],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy issue fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };
}
