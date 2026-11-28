using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;

/// <summary>
/// The personal auto line: eleven coverages, thirteen rating factors and twelve underwriting questions
/// (ARCHITECTURE.md §5.1, docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// <para>
/// The configuration follows the line draft of the analysis: coverages, limit options, factor bands and
/// questions are its data; the rates, multipliers and thresholds are pilot placeholders, not market
/// rates. Everything the engine reads is here and nothing about auto is in the engine, so a tariff
/// change is an edit of this file and a bump of <see cref="LineDefinition.CatalogVersion"/>.
/// </para>
/// <para>
/// Two choices differ from the draft, and both are corrections rather than additions:
/// </para>
/// <list type="bullet">
/// <item>
/// The bodily injury and property damage coverages are not <see cref="CoverageDefinition.Mandatory"/>:
/// the line sells liability either as the pair or as a combined single limit, and a flag cannot say
/// "one of". The pair is expressed as a <see cref="CoverageRequirement"/>, which the policy rules
/// enforce and which keeps the combined single limit selectable on its own.
/// </item>
/// <item>
/// The vehicle-age factor reads <c>vehicle.age</c>, not <c>vehicle.year</c>: its bands are ages in
/// years, and a source named for a calendar year would put a 2021 vehicle in the "13 and older" band.
/// </item>
/// <item>
/// The household-driver question carries no effect. The draft refers a listed driver younger than 25,
/// but a <see cref="QuestionEffect"/> threshold fires on a value that is <em>at least</em> its minimum —
/// "the oldest party the answer names is 25 or more" — which is the opposite test. Writing it as data
/// would refer the wrong policies, so the referral waits for a rule the model can express.
/// </item>
/// </list>
/// <para>
/// Ranges are half-open, <c>[Min, Max)</c>, as the loader requires, so the bands a range factor declares
/// leave no gap: driver age 21 to 24 is <c>[21, 25)</c>, vehicle age 4 to 7 is <c>[4, 8)</c>.
/// </para>
/// </remarks>
internal static class AutoLine
{
    private const string CommercialUse = "underwriting.commercial_use";
    private const string BusinessUse = "underwriting.business_use";
    private const string VehicleModified = "underwriting.vehicle_modified";
    private const string MajorViolation = "underwriting.major_violation";
    private const string LicenceSuspended = "underwriting.licence_suspended";

    /// <summary>The coverages priced by the territory, the usage and the damage factors.</summary>
    private static readonly string[] TerritoryPriced =
    [
        "AUTO_LIAB_BI", "AUTO_LIAB_PD", "AUTO_LIAB_CSL", "AUTO_MEDPAY", "AUTO_PIP", "AUTO_COMP", "AUTO_COLL",
    ];

    /// <summary>The coverages priced by the driver and the record, which do not reach the assistance covers.</summary>
    private static readonly string[] DriverPriced =
    [
        "AUTO_LIAB_BI", "AUTO_LIAB_PD", "AUTO_LIAB_CSL", "AUTO_MEDPAY", "AUTO_PIP", "AUTO_UM", "AUTO_UIM",
        "AUTO_COMP", "AUTO_COLL",
    ];

    /// <summary>The coverages priced by the passive safety devices of the vehicle.</summary>
    private static readonly string[] SafetyPriced = ["AUTO_MEDPAY", "AUTO_PIP", "AUTO_COMP", "AUTO_COLL"];

    /// <summary>The own-damage coverages priced by the value and the age of the vehicle.</summary>
    private static readonly string[] DamagePriced = ["AUTO_COMP", "AUTO_COLL"];

    /// <summary>Every coverage of the line.</summary>
    private static readonly string[] EveryCoverage = ["*"];

    /// <summary>
    /// The line, as the catalog publishes it. Built once: the records are immutable, so every reader of
    /// the catalog shares the same instance and the same catalog version.
    /// </summary>
    internal static LineDefinition Definition { get; } = new()
    {
        Code = "LOB_AUTO",
        Name = "Personal auto",
        SubjectType = InsuredObjectType.Vehicle,
        Currency = "EUR",
        CatalogVersion = 1,
        Coverages =
        [
            new CoverageDefinition
            {
                Code = "AUTO_LIAB_BI",
                Label = "Bodily injury liability",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 120m),
                LimitSets =
                [
                    Split("BI_100_200", "100 000 / 200 000", 100000m, 200000m, 0.9000m),
                    Split("BI_200_400", "200 000 / 400 000", 200000m, 400000m, 1.0000m),
                    Split("BI_300_600", "300 000 / 600 000", 300000m, 600000m, 1.1500m),
                    Split("BI_500_1000", "500 000 / 1 000 000", 500000m, 1000000m, 1.3500m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_LIAB_PD",
                Label = "Property damage liability",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 60m),
                LimitSets =
                [
                    Accident("PD_50", "50 000", 50000m, 0.9000m),
                    Accident("PD_100", "100 000", 100000m, 1.0000m),
                    Accident("PD_200", "200 000", 200000m, 1.1000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_LIAB_CSL",
                Label = "Combined single limit liability",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 150m),
                LimitSets =
                [
                    Accident("CSL_300", "300 000 combined single limit", 300000m, 0.9500m),
                    Accident("CSL_500", "500 000 combined single limit", 500000m, 1.0000m),
                    Accident("CSL_1000", "1 000 000 combined single limit", 1000000m, 1.2000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_MEDPAY",
                Label = "Medical payments",
                Category = CoverageCategory.Medical,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 25m),
                LimitSets =
                [
                    Person("MP_5", "5 000 per person", 5000m, 0.8500m),
                    Person("MP_10", "10 000 per person", 10000m, 1.0000m),
                    Person("MP_25", "25 000 per person", 25000m, 1.3000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_PIP",
                Label = "Personal injury protection",
                Category = CoverageCategory.Medical,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 40m),
                LimitSets =
                [
                    Person("PIP_10", "10 000 per person", 10000m, 0.8500m),
                    Person("PIP_25", "25 000 per person", 25000m, 1.0000m),
                    Person("PIP_50", "50 000 per person", 50000m, 1.2500m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_UM",
                Label = "Uninsured motorists",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 30m),
                LimitSets =
                [
                    Split("UM_100_200", "100 000 / 200 000", 100000m, 200000m, 0.9000m),
                    Split("UM_300_600", "300 000 / 600 000", 300000m, 600000m, 1.0000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_UIM",
                Label = "Underinsured motorists",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 15m),
                LimitSets =
                [
                    Split("UIM_100_200", "100 000 / 200 000", 100000m, 200000m, 1.0000m),
                    Split("UIM_300_600", "300 000 / 600 000", 300000m, 600000m, 1.1500m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_COMP",
                Label = "Comprehensive",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 90m),
                LimitSets = [InsuredValue("COMP_ACV", "Actual cash value")],
                Deductibles =
                [
                    FixedDeductible(150m, 1.0000m),
                    FixedDeductible(300m, 0.9000m),
                    FixedDeductible(500m, 0.8000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_COLL",
                Label = "Collision",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 180m),
                LimitSets = [InsuredValue("COLL_ACV", "Actual cash value")],
                Deductibles =
                [
                    FixedDeductible(150m, 1.0000m),
                    FixedDeductible(300m, 0.9000m),
                    FixedDeductible(500m, 0.8000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_TOWING",
                Label = "Towing and labor",
                Category = CoverageCategory.Assistance,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 12m),
                LimitSets =
                [
                    Occurrence("TOW_100", "100 per occurrence", 100m, 0.9000m),
                    Occurrence("TOW_250", "250 per occurrence", 250m, 1.0000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_RENTAL",
                Label = "Transportation expenses",
                Category = CoverageCategory.Assistance,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 20m),
                LimitSets =
                [
                    Day("RENT_25", "25 per day", 25m, 1.0000m),
                    Day("RENT_40", "40 per day", 40m, 1.3000m),
                ],
            },
        ],
        Requirements =
        [
            // The line sells liability either as bodily injury and property damage together or as one
            // combined single limit, never both and never neither (docs/policy-rules.md §3).
            new CoverageRequirement(
                "AUTO_LIABILITY_FORM",
                [
                    ["AUTO_LIAB_BI", "AUTO_LIAB_PD"],
                    ["AUTO_LIAB_CSL"],
                ]),
        ],
        Factors =
        [
            Choice("AUTO_TERRITORY", "Territory of the garaging address", "Q_AUTO_GARAGING", TerritoryPriced,
                ("RIGA_CENTER", "Riga, centre", 1.2000m),
                ("RIGA", "Riga, other districts", 1.1000m),
                ("OTHER_CITY", "Another city", 1.0000m),
                ("RURAL", "Rural area", 0.9000m)),
            Range("AUTO_VEHICLE_GROUP", "Vehicle group by cost when new", "vehicle.costNew", DamagePriced,
                ("G1", "Below 10 000", 0m, 10000m, 0.8000m),
                ("G2", "10 000 to 20 000", 10000m, 20000m, 0.9500m),
                ("G3", "20 000 to 35 000", 20000m, 35000m, 1.1000m),
                ("G4", "35 000 to 60 000", 35000m, 60000m, 1.3000m),
                ("G5", "Above 60 000", 60000m, null, 1.5500m)),
            Range("AUTO_VEHICLE_AGE", "Age of the vehicle in years", "vehicle.age", DamagePriced,
                ("V0_3", "0 to 3 years", 0m, 4m, 1.1000m),
                ("V4_7", "4 to 7 years", 4m, 8m, 1.0000m),
                ("V8_12", "8 to 12 years", 8m, 13m, 0.9200m),
                ("V13P", "13 years and older", 13m, null, 0.8500m)),
            Range("AUTO_DRIVER_AGE_BAND", "Age of the main driver", "driver.age", DriverPriced,
                ("A_LT21", "Under 21", 16m, 21m, 1.8000m),
                ("A_21_24", "21 to 24", 21m, 25m, 1.4500m),
                ("A_25_29", "25 to 29", 25m, 30m, 1.1500m),
                ("A_30_59", "30 to 59", 30m, 60m, 1.0000m),
                ("A_60P", "60 and older", 60m, null, 1.0500m)),
            Range("AUTO_DRIVER_EXPERIENCE", "Years of driving experience", "driver.licenseYears", DriverPriced,
                ("EXP_LT2", "Less than 2 years", 0m, 2m, 1.3500m),
                ("EXP_2_5", "2 to 5 years", 2m, 5m, 1.1500m),
                ("EXP_5P", "5 years and more", 5m, null, 1.0000m)),
            Choice("AUTO_USAGE", "Use of the vehicle", "Q_AUTO_USAGE", DriverPriced,
                ("PLEASURE", "Private use without commuting", 0.9500m),
                ("COMMUTE", "Commuting to work or study", 1.0000m),
                ("BUSINESS", "Business use", 1.2500m),
                ("FARM", "Farm use", 1.0500m)),
            Range("AUTO_ANNUAL_MILEAGE", "Annual mileage in kilometres", "Q_AUTO_ANNUAL_MILEAGE", DriverPriced,
                ("KM_LT10", "Below 10 000 km", 0m, 10000m, 0.9500m),
                ("KM_10_20", "10 000 to 20 000 km", 10000m, 20000m, 1.0000m),
                ("KM_20_30", "20 000 to 30 000 km", 20000m, 30000m, 1.1200m),
                ("KM_30P", "30 000 km and more", 30000m, null, 1.3000m)),
            Range("AUTO_COMMUTE_DISTANCE", "One-way distance to work in kilometres", "Q_AUTO_COMMUTE_KM", DriverPriced,
                ("DIST_0_10", "Up to 10 km", 0m, 10m, 1.0000m),
                ("DIST_11_30", "11 to 30 km", 10m, 30m, 1.0500m),
                ("DIST_31P", "31 km and more", 30m, null, 1.1200m)),
            Range("AUTO_MULTI_VEHICLE", "Vehicles on the policy", "policy.objects(VEHICLE).count", EveryCoverage,
                ("MV_1", "One vehicle", 1m, 2m, 1.0000m),
                ("MV_2", "Two vehicles", 2m, 3m, 0.9500m),
                ("MV_3P", "Three vehicles and more", 3m, null, 0.9000m)),
            Choice("AUTO_SAFETY_DEVICES", "Passive safety devices", "vehicle.safety", SafetyPriced,
                ("SAFE_FULL", "Airbags, ABS and ESP", 0.9500m),
                ("SAFE_PART", "Partial", 0.9800m),
                ("SAFE_NONE", "None", 1.0500m)),
            Choice("AUTO_THEFT_DEVICE", "Anti-theft device", "vehicle.antiTheft", ["AUTO_COMP"],
                ("AT_YES", "Factory or certified device", 0.9700m),
                ("AT_NO", "None", 1.0000m)),
            Range("AUTO_RECORD_POINTS", "Losses and violations in the last three years, in points",
                "Q_AUTO_PRIOR_LOSSES + Q_AUTO_VIOLATIONS", DriverPriced,
                ("REC_0", "No points", 0m, 1m, 1.0000m),
                ("REC_1_2", "1 to 2 points", 1m, 3m, 1.1500m),
                ("REC_3_4", "3 to 4 points", 3m, 5m, 1.3500m),
                ("REC_5P", "5 points and more", 5m, null, 1.6000m)),
            Choice("AUTO_PRIOR_INSURANCE", "Continuity of insurance", "Q_AUTO_PRIOR_INSURANCE", EveryCoverage,
                ("PRIOR_YES", "Insured for the last twelve months", 0.9500m),
                ("PRIOR_NO", "No insurance or a gap", 1.1000m)),
        ],
        Questions =
        [
            new QuestionDefinition
            {
                Code = "Q_AUTO_USAGE",
                Label = "How is the vehicle used?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["PLEASURE", "COMMUTE", "BUSINESS", "FARM"],
                Effects =
                [
                    FactorEffect("AUTO_USAGE"),
                    Refer("BUSINESS", CommercialUse),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_ANNUAL_MILEAGE",
                Label = "Annual mileage in kilometres",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                Effects = [FactorEffect("AUTO_ANNUAL_MILEAGE")],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_COMMUTE_KM",
                Label = "One-way distance to work or study in kilometres, zero when there is no commute",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                ShowWhen = new AnswerCondition("Q_AUTO_USAGE", ["COMMUTE", "BUSINESS"]),
                Effects = [FactorEffect("AUTO_COMMUTE_DISTANCE")],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_GARAGING",
                Label = "Where is the vehicle parked overnight?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["RIGA_CENTER", "RIGA", "OTHER_CITY", "RURAL"],
                Effects = [FactorEffect("AUTO_TERRITORY")],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_PRIMARY_DRIVER",
                Label = "Who is the main driver?",
                Version = 1,
                AnswerType = AnswerType.PartyReference,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    FactorEffect("AUTO_DRIVER_AGE_BAND"),
                    FactorEffect("AUTO_DRIVER_EXPERIENCE"),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_HOUSEHOLD_DRIVERS",
                Label = "Which other household members hold a licence and may drive the vehicle?",
                Version = 1,
                AnswerType = AnswerType.PartyList,
                RequiredFrom = PolicyStatus.Bound,
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_OWNERSHIP",
                Label = "Is the vehicle owned, leased or financed?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Bound,
                Options = ["OWNED", "LEASED", "FINANCED"],
                Effects =
                [
                    Require("AUTO_COMP", "LEASED"),
                    Require("AUTO_COLL", "LEASED"),
                    Require("AUTO_COMP", "FINANCED"),
                    Require("AUTO_COLL", "FINANCED"),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_VEHICLE_MODS",
                Label = "Does the vehicle carry non-factory modifications such as tuning, gas equipment or a body kit?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Bound,
                Effects = [Refer("true", VehicleModified)],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_BUSINESS_USE",
                Label = "Is the vehicle used for delivery, taxi or ride sharing?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Quote,
                Effects = [Refuse("true", BusinessUse)],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_PRIOR_LOSSES",
                Label = "How many own-damage or liability losses were there in the last three years?",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                Effects = [FactorEffect("AUTO_RECORD_POINTS")],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_VIOLATIONS",
                Label = "Were there traffic violations or a licence suspension in the last three years?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Quote,
                Options = ["NONE", "MINOR", "MAJOR"],
                Effects =
                [
                    FactorEffect("AUTO_RECORD_POINTS"),
                    Refer("MAJOR", MajorViolation),
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_LICENSE_STATUS",
                Label = "Is the driver's licence valid and not suspended?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Bound,
                Effects = [Refuse("false", LicenceSuspended)],
            },
        ],
        RequiredWhenFinanced = ["AUTO_COMP", "AUTO_COLL"],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy issue fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };

    private static LimitSet Split(string key, string label, decimal perPerson, decimal perAccident, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerPerson, perPerson), new LimitEntry(LimitScope.PerAccident, perAccident)], multiplier);

    private static LimitSet Person(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerPerson, amount)], multiplier);

    private static LimitSet Accident(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerAccident, amount)], multiplier);

    private static LimitSet Occurrence(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerOccurrence, amount)], multiplier);

    private static LimitSet Day(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerDay, amount)], multiplier);

    /// <summary>A limit set whose only limit is the insured value of the object; the catalog publishes zero.</summary>
    private static LimitSet InsuredValue(string key, string label) =>
        new(key, label, [new LimitEntry(LimitScope.SumInsured, 0m)], 1.0000m);

    private static DeductibleOption FixedDeductible(decimal amount, decimal multiplier) =>
        new(null, DeductibleType.Fixed, amount, DeductibleBasis.PerClaim, multiplier);

    private static FactorDefinition Choice(
        string code,
        string label,
        string source,
        IReadOnlyList<string> appliesTo,
        params (string Key, string Label, decimal Multiplier)[] bands) => new()
        {
            Code = code,
            Label = label,
            Kind = FactorKind.Choice,
            Source = source,
            AppliesTo = appliesTo,
            Bands = [.. bands.Select(band => new FactorBand(band.Key, band.Label, null, null, band.Multiplier))],
        };

    private static FactorDefinition Range(
        string code,
        string label,
        string source,
        IReadOnlyList<string> appliesTo,
        params (string Key, string Label, decimal? Min, decimal? Max, decimal Multiplier)[] bands) => new()
        {
            Code = code,
            Label = label,
            Kind = FactorKind.Range,
            Source = source,
            AppliesTo = appliesTo,
            Bands = [.. bands.Select(band => new FactorBand(band.Key, band.Label, band.Min, band.Max, band.Multiplier))],
        };

    private static QuestionEffect FactorEffect(string factorCode) => new()
    {
        Kind = QuestionEffectKind.Factor,
        Target = factorCode,
    };

    private static QuestionEffect Refer(string? answerKey, string reason) => new()
    {
        Kind = QuestionEffectKind.Refer,
        AnswerKey = answerKey,
        Reason = ErrorCode.Create(reason),
    };

    private static QuestionEffect Refuse(string? answerKey, string reason) => new()
    {
        Kind = QuestionEffectKind.Decline,
        AnswerKey = answerKey,
        Reason = ErrorCode.Create(reason),
    };

    private static QuestionEffect Require(string coverageCode, string? answerKey) => new()
    {
        Kind = QuestionEffectKind.RequireCoverage,
        AnswerKey = answerKey,
        Target = coverageCode,
    };
}
