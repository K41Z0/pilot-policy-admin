using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Domain.Tests.Rating;

/// <summary>
/// The catalogs of the worked examples of docs/rating-model-v1.md §6, and the requests that price them.
/// </summary>
/// <remarks>
/// The figures the rating suite asserts are the ones the model publishes, so the lines here carry the
/// rates, bands, limit sets and deductibles those figures are computed from. They are not the tariff of
/// the pilot — each pilot line is a configuration slice of its own card — but they are the same shape of
/// data, and the requests they price are the same shape of selection.
/// </remarks>
internal static class RatingTestData
{
    internal static readonly Guid VehicleId = Guid.Parse("e5a9c318-6f42-4b7d-8c05-1d9e3a7b6c24");
    internal static readonly Guid TripId = Guid.Parse("0b7f3a52-9c41-4d1e-8a6f-2d5c7e9b1f03");
    internal static readonly Guid DwellingId = Guid.Parse("6c2d8e14-3f57-4a90-b6d1-84e2f0a9c735");
    internal static readonly Guid TravellerId = Guid.Parse("a1c4e7f2-5b83-4d69-9e0a-3f7b1d8c2e46");

    /// <summary>The catalog of the auto example: seven coverages and the thirteen factors that price them.</summary>
    internal static LineDefinition AutoLine() => new()
    {
        Code = "LOB_AUTO",
        Name = "Personal auto",
        SubjectType = InsuredObjectType.Vehicle,
        Currency = "EUR",
        CatalogVersion = 1,
        Coverages =
        [
            Coverage("AUTO_LIAB_BI", "Bodily injury liability", CoverageCategory.Liability, 120m,
                [
                    new LimitSet("BI_100_200", "100 000 / 200 000", [Person(100000m), Accident(200000m)], 0.9000m),
                    new LimitSet("BI_300_600", "300 000 / 600 000", [Person(300000m), Accident(600000m)], 1.1500m),
                ]),
            Coverage("AUTO_LIAB_PD", "Property damage liability", CoverageCategory.Liability, 60m,
                [new LimitSet("PD_100", "100 000", [Accident(100000m)], 1.0000m)]),
            Coverage("AUTO_MEDPAY", "Medical payments", CoverageCategory.Medical, 25m,
                [
                    new LimitSet("MED_10", "10 000 per person", [Person(10000m)], 1.0000m),
                    new LimitSet("MED_25", "25 000 per person", [Person(25000m)], 1.3000m),
                ]),
            Coverage("AUTO_COMP", "Comprehensive", CoverageCategory.Property, 90m,
                [new LimitSet("COMP_ACV", "Actual cash value", [Insured()], 1.0000m)],
                [Fixed(150m, 1.0000m), Fixed(300m, 0.9000m), Fixed(500m, 0.8000m)]),
            Coverage("AUTO_COLL", "Collision", CoverageCategory.Property, 180m,
                [new LimitSet("COLL_ACV", "Actual cash value", [Insured()], 1.0000m)],
                [Fixed(150m, 1.0000m), Fixed(300m, 0.9000m), Fixed(500m, 0.8000m)]),
            Coverage("AUTO_TOWING", "Towing and labor", CoverageCategory.Assistance, 12m,
                [new LimitSet("TOW_250", "250 per occurrence", [Occurrence(250m)], 1.0000m)]),
            Coverage("AUTO_RENTAL", "Transportation expenses", CoverageCategory.Assistance, 20m,
                [new LimitSet("RENTAL_25", "25 per day", [Day(25m)], 1.0000m)]),
        ],
        Factors =
        [
            Named("AUTO_TERRITORY", "Territory", "Q_AUTO_GARAGING",
                LiabilityAndDamage,
                ("RIGA_CENTER", 1.2000m), ("RIGA", 1.1000m), ("OTHER_CITY", 1.0000m), ("RURAL", 0.9000m)),
            Ranged("AUTO_DRIVER_AGE", "Age of the main driver", "driver.age",
                LiabilityAndDamage,
                (null, 21m, 1.8000m), (21m, 25m, 1.4500m), (25m, 30m, 1.1500m), (30m, 60m, 1.0000m), (60m, null, 1.0500m)),
            Ranged("AUTO_DRIVER_EXPERIENCE", "Driving experience", "driver.licenseYears",
                LiabilityAndDamage,
                (null, 2m, 1.3500m), (2m, 5m, 1.1500m), (5m, null, 1.0000m)),
            Named("AUTO_USAGE", "Use of the vehicle", "Q_AUTO_USAGE",
                LiabilityAndDamage,
                ("PLEASURE", 0.9500m), ("COMMUTE", 1.0000m), ("BUSINESS", 1.2500m), ("FARM", 1.0500m)),
            Ranged("AUTO_ANNUAL_MILEAGE", "Annual mileage", "Q_AUTO_ANNUAL_MILEAGE",
                LiabilityAndDamage,
                (null, 10000m, 0.9500m), (10000m, 20000m, 1.0000m), (20000m, 30000m, 1.1200m), (30000m, null, 1.3000m)),
            Ranged("AUTO_COMMUTE_DISTANCE", "Distance to work", "Q_AUTO_COMMUTE_KM",
                LiabilityAndDamage,
                (null, 10m, 1.0000m), (10m, 30m, 1.0500m), (30m, null, 1.1200m)),
            Ranged("AUTO_MULTI_VEHICLE", "Vehicles on the policy", "policy.objects(VEHICLE).count",
                EveryCoverage,
                (null, 2m, 1.0000m), (2m, 3m, 0.9500m), (3m, null, 0.9000m)),
            Ranged("AUTO_RECORD_POINTS", "Accidents and violations", "Q_AUTO_PRIOR_LOSSES + Q_AUTO_VIOLATIONS",
                LiabilityAndDamage,
                (null, 1m, 1.0000m), (1m, 3m, 1.1500m), (3m, 5m, 1.3500m), (5m, null, 1.6000m)),
            Named("AUTO_PRIOR_INSURANCE", "Continuity of insurance", "Q_AUTO_PRIOR_INSURANCE",
                EveryCoverage,
                ("PRIOR_YES", 0.9500m), ("PRIOR_NO", 1.1000m)),
            Ranged("AUTO_VEHICLE_GROUP", "Vehicle group by cost new", "vehicle.costNew",
                ["AUTO_COMP", "AUTO_COLL"],
                (null, 10000m, 0.8000m), (10000m, 20000m, 0.9500m), (20000m, 35000m, 1.1000m),
                (35000m, 60000m, 1.3000m), (60000m, null, 1.5500m)),
            Named("AUTO_SAFETY", "Passive safety devices", "vehicle.safety",
                ["AUTO_MEDPAY", "AUTO_COMP", "AUTO_COLL"],
                ("FULL", 0.9500m), ("PARTIAL", 0.9800m), ("NONE", 1.0500m)),
            Named("AUTO_THEFT", "Anti-theft device", "vehicle.antiTheft",
                ["AUTO_COMP"],
                ("YES", 0.9700m), ("NO", 1.0000m)),
            Ranged("AUTO_VEHICLE_AGE", "Age of the vehicle", "vehicle.age",
                ["AUTO_COMP", "AUTO_COLL"],
                (null, 4m, 1.1000m), (4m, 8m, 1.0000m), (8m, 13m, 0.9200m), (13m, null, 0.8500m)),
        ],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy issue fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };

    /// <summary>The catalog of the travel example: three priced coverages and the factors of the line.</summary>
    internal static LineDefinition TravelLine() => new()
    {
        Code = "LOB_TRAVEL",
        Name = "Travel",
        SubjectType = InsuredObjectType.Trip,
        Currency = "EUR",
        CatalogVersion = 1,
        Coverages =
        [
            Coverage("TRV_MED", "Emergency medical expenses", CoverageCategory.Medical, 18m,
                [
                    new LimitSet("MED_100", "100 000", [Person(100000m)], 1.0000m),
                    new LimitSet("MED_250", "250 000", [Person(250000m)], 1.2500m),
                ],
                basis: ExposureBasis.PerPersonTrip,
                mandatory: true),
            Coverage("TRV_LIAB", "Personal liability", CoverageCategory.Liability, 4m,
                [new LimitSet("LIAB_100", "100 000", [Occurrence(100000m)], 1.0000m)],
                basis: ExposureBasis.FlatPolicy),
            Coverage("TRV_AD_D", "Accidental death and dismemberment", CoverageCategory.Medical, 5m,
                [new LimitSet("ADD_50", "50 000", [Person(50000m)], 1.0000m)],
                basis: ExposureBasis.PerPersonTrip),
            Coverage("TRV_CANCEL", "Trip cancellation", CoverageCategory.Financial, 4.5m,
                [new LimitSet("CANCEL_COST", "Cost of the trip", [Insured()], 1.0000m)],
                basis: ExposureBasis.PerTrip,
                rateType: RateType.PercentOfExposure),
        ],
        Factors =
        [
            Named("TRV_DEST_ZONE", "Destination zone", "Q_TRV_DESTINATION",
                EveryCoverage,
                ("EU", 0.8500m), ("EUROPE", 1.0000m), ("AMERICAS", 1.3000m), ("OTHER", 1.5500m)),
            Ranged("TRV_DURATION", "Duration of the trip", "Q_TRV_DATES",
                ["TRV_MED", "TRV_AD_D", "TRV_LIAB"],
                (null, 8m, 1.0000m), (8m, 15m, 1.2500m), (15m, 31m, 1.5500m), (31m, 91m, 2.1000m)),
            Ranged("TRV_AGE", "Age of the oldest traveller", "Q_TRV_TRAVELLERS",
                EveryCoverage,
                (null, 18m, 0.7000m), (18m, 36m, 0.9000m), (36m, 61m, 1.0000m), (61m, 71m, 1.3500m),
                (71m, 76m, 1.7500m), (76m, null, 2.2000m)),
            Named("TRV_PLAN", "Plan", "policy.planCode",
                EveryCoverage,
                ("BASIC", 0.8000m), ("STANDARD", 1.0000m), ("PLUS", 1.2500m)),
            Ranged("TRV_TRAVELLERS", "Number of travellers", "trip.travellers.count",
                ["TRV_MED", "TRV_AD_D"],
                (1m, 2m, 1.0000m), (2m, 3m, 0.9500m), (3m, null, 0.9000m)),
            Named("TRV_TRIP_TYPE", "Type of trip", "trip.tripType",
                EveryCoverage,
                ("ONE_TRIP", 1.0000m), ("ANNUAL", 2.6000m)),
            Named("TRV_SPORTS", "Active holidays", "Q_TRV_ACTIVITIES",
                ["TRV_MED", "TRV_AD_D"],
                ("SPORT_NO", 1.0000m), ("SPORT_YES", 1.1500m), ("SPORT_EXTREME", 1.6000m)),
            Named("TRV_PREEXISTING", "Waiver of the pre-existing condition exclusion", "Q_TRV_PREEXISTING",
                ["TRV_MED", "TRV_CANCEL"],
                ("EXCLUDED", 1.0000m), ("WAIVER", 1.2000m)),
        ],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy issue fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };

    /// <summary>The catalog of the property lines the exposure tests price: a dwelling, its structures, and its liability.</summary>
    internal static LineDefinition PropertyLine() => new()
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
                Label = "A - Dwelling",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerLocationYear,
                Rate = new Rate(RateType.PerMille, 1.1m, "replacementCost"),
                LimitSets = [new LimitSet("A_FULL", "Replacement cost", [Insured()], 1.0000m)],
                Deductibles = [BaseDeductible(150m, 1.0000m), BaseDeductible(300m, 0.9300m)],
            },
            new CoverageDefinition
            {
                Code = "PROP_B",
                Label = "B - Other structures",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerLocationYear,
                Rate = new Rate(RateType.PerMille, 0.9m),
                LimitSets =
                [
                    new LimitSet("B_10", "10 per cent of A", [new LimitEntry(LimitScope.SumInsured, 0m, new DerivedFrom("PROP_A", 10m))], 1.0000m),
                ],
                Deductibles = [BaseDeductible(150m, 1.0000m), BaseDeductible(300m, 0.9300m)],
            },
            Coverage("PROP_E", "E - Personal liability", CoverageCategory.Liability, 25m,
                [new LimitSet("E_300", "300 000", [Occurrence(300000m)], 1.0000m)],
                basis: ExposureBasis.FlatPolicy,
                scope: CoverageScope.PerPolicy),
        ],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy issue fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };

    /// <summary>An engine over the given lines, or a failed assertion: a test catalog must be priceable.</summary>
    internal static RatingEngine Engine(params LineDefinition[] lines) =>
        RatingEngine.Create(lines).Value;

    internal static RatingEngine AutoEngine() => Engine(AutoLine());

    /// <summary>The risk of the auto example of docs/rating-model-v1.md §6, with the given values replaced.</summary>
    internal static Dictionary<string, FactorValue> AutoRisk(params (string Source, FactorValue Value)[] replacements)
    {
        Dictionary<string, FactorValue> values = new(StringComparer.Ordinal)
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
            ["vehicle.safety"] = FactorValue.FromChoice("FULL"),
            ["vehicle.antiTheft"] = FactorValue.FromChoice("YES"),
            ["vehicle.age"] = FactorValue.FromNumber(4m),
        };

        foreach ((string source, FactorValue value) in replacements)
        {
            values[source] = value;
        }

        return values;
    }

    /// <summary>The risk of the auto example without the given sources: the request of a factor that is missing.</summary>
    internal static Dictionary<string, FactorValue> AutoRiskWithout(params string[] sources)
    {
        Dictionary<string, FactorValue> values = AutoRisk();
        foreach (string source in sources)
        {
            values.Remove(source);
        }

        return values;
    }

    internal static RatingRequest AutoRequest(IReadOnlyDictionary<string, FactorValue>? factors = null)
    {
        IReadOnlyDictionary<string, FactorValue> risk = factors ?? AutoRisk();

        return new RatingRequest
        {
            LobCode = "LOB_AUTO",
            CatalogVersion = 1,
            Objects = [new Vehicle { ObjectId = VehicleId, SumInsured = 28000m, CostNew = 28000m }],
            Coverages =
            [
                Liability(risk, "BI_300_600"),
                PropertyDamage(risk),
                MedicalPayments(risk),
                Comprehensive(risk),
                Collision(risk),
                Towing(risk),
                Rental(risk),
            ],
        };
    }

    internal static CoverageSelection Liability(IReadOnlyDictionary<string, FactorValue> factors, string limitSetKey) =>
        limitSetKey switch
        {
            "BI_100_200" => Selection("AUTO_LIAB_BI", limitSetKey, factors, VehicleId,
                limits: [new Limit(LimitScope.PerPerson, 100000m), new Limit(LimitScope.PerAccident, 200000m)]),
            _ => Selection("AUTO_LIAB_BI", limitSetKey, factors, VehicleId,
                limits: [new Limit(LimitScope.PerPerson, 300000m), new Limit(LimitScope.PerAccident, 600000m)]),
        };

    internal static CoverageSelection PropertyDamage(IReadOnlyDictionary<string, FactorValue> factors) =>
        Selection("AUTO_LIAB_PD", "PD_100", factors, VehicleId, limits: [new Limit(LimitScope.PerAccident, 100000m)]);

    internal static CoverageSelection MedicalPayments(IReadOnlyDictionary<string, FactorValue> factors) =>
        Selection("AUTO_MEDPAY", "MED_10", factors, VehicleId, limits: [new Limit(LimitScope.PerPerson, 10000m)]);

    internal static CoverageSelection Comprehensive(IReadOnlyDictionary<string, FactorValue> factors, decimal deductible = 300m) =>
        Selection("AUTO_COMP", "COMP_ACV", factors, VehicleId,
            deductible: new Deductible(DeductibleType.Fixed, deductible, DeductibleBasis.PerClaim),
            limits: [new Limit(LimitScope.SumInsured, 28000m)]);

    internal static CoverageSelection Collision(IReadOnlyDictionary<string, FactorValue> factors, decimal deductible = 300m) =>
        Selection("AUTO_COLL", "COLL_ACV", factors, VehicleId,
            deductible: new Deductible(DeductibleType.Fixed, deductible, DeductibleBasis.PerClaim),
            limits: [new Limit(LimitScope.SumInsured, 28000m)]);

    internal static CoverageSelection Towing(IReadOnlyDictionary<string, FactorValue> factors) =>
        Selection("AUTO_TOWING", "TOW_250", factors, VehicleId, limits: [new Limit(LimitScope.PerOccurrence, 250m)]);

    internal static CoverageSelection Rental(IReadOnlyDictionary<string, FactorValue> factors) =>
        Selection("AUTO_RENTAL", "RENTAL_25", factors, VehicleId, limits: [new Limit(LimitScope.PerDay, 25m)]);

    /// <summary>The risk of the travel example: Spain, ten days, one traveller of 41, the standard plan.</summary>
    internal static Dictionary<string, FactorValue> TravelRisk(params (string Source, FactorValue Value)[] replacements)
    {
        Dictionary<string, FactorValue> values = new(StringComparer.Ordinal)
        {
            ["Q_TRV_DESTINATION"] = FactorValue.FromChoice("EU"),
            ["Q_TRV_DATES"] = FactorValue.FromNumber(10m),
            ["Q_TRV_TRAVELLERS"] = FactorValue.FromNumber(41m),
            ["policy.planCode"] = FactorValue.FromChoice("STANDARD"),
            ["trip.travellers.count"] = FactorValue.FromNumber(1m),
            ["trip.tripType"] = FactorValue.FromChoice("ONE_TRIP"),
            ["Q_TRV_ACTIVITIES"] = FactorValue.FromChoice("SPORT_NO"),
            ["Q_TRV_PREEXISTING"] = FactorValue.FromChoice("EXCLUDED"),
        };

        foreach ((string source, FactorValue value) in replacements)
        {
            values[source] = value;
        }

        return values;
    }

    internal static RatingRequest TravelRequest(IReadOnlyDictionary<string, FactorValue>? factors = null, int travellers = 1)
    {
        IReadOnlyDictionary<string, FactorValue> risk = factors ?? TravelRisk();

        return new RatingRequest
        {
            LobCode = "LOB_TRAVEL",
            CatalogVersion = 1,
            Objects = [Trip(travellers)],
            Coverages =
            [
                TravelMedical(risk),
                TravelLiability(risk),
                TravelAccidentalDeath(risk),
            ],
        };
    }

    internal static CoverageSelection TravelMedical(IReadOnlyDictionary<string, FactorValue>? factors = null, Guid? objectId = null) =>
        Selection("TRV_MED", "MED_100", factors ?? TravelRisk(), objectId ?? TripId,
            limits: [new Limit(LimitScope.PerPerson, 100000m)]);

    internal static CoverageSelection TravelLiability(IReadOnlyDictionary<string, FactorValue>? factors = null) =>
        Selection("TRV_LIAB", "LIAB_100", factors ?? TravelRisk(), null,
            limits: [new Limit(LimitScope.PerOccurrence, 100000m)]);

    internal static CoverageSelection TravelAccidentalDeath(IReadOnlyDictionary<string, FactorValue>? factors = null) =>
        Selection("TRV_AD_D", "ADD_50", factors ?? TravelRisk(), TripId,
            limits: [new Limit(LimitScope.PerPerson, 50000m)]);

    internal static CoverageSelection TravelCancellation(IReadOnlyDictionary<string, FactorValue>? factors = null) =>
        Selection("TRV_CANCEL", "CANCEL_COST", factors ?? TravelRisk(), TripId,
            limits: [new Limit(LimitScope.SumInsured, 2600m)]);

    internal static Trip Trip(int travellers) => new()
    {
        ObjectId = TripId,
        SumInsured = 2600m,
        TripCost = 2600m,
        TravellerPartyIds = [.. TravellerIds.Take(travellers)],
    };

    private static readonly Guid[] TravellerIds =
    [
        Guid.Parse("a1c4e7f2-5b83-4d69-9e0a-3f7b1d8c2e46"),
        Guid.Parse("f3b8d1a6-2c74-4e59-a0d8-7c1e5b9f4623"),
        Guid.Parse("9d5e2c71-84b3-4f16-8a2e-6b0d3c7f1e59"),
    ];

    private static readonly IReadOnlyDictionary<string, FactorValue> NoFactors =
        new Dictionary<string, FactorValue>(StringComparer.Ordinal);

    internal static CoverageSelection Dwelling(IReadOnlyDictionary<string, FactorValue>? factors = null, decimal deductible = 300m, decimal insuredValue = 180000m) =>
        Selection("PROP_A", "A_FULL", factors ?? NoFactors, DwellingId,
            deductible: new Deductible(DeductibleType.Fixed, deductible, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE"),
            limits: [new Limit(LimitScope.SumInsured, insuredValue)]);

    internal static CoverageSelection OtherStructures(IReadOnlyDictionary<string, FactorValue>? factors = null, decimal deductible = 300m) =>
        Selection("PROP_B", "B_10", factors ?? NoFactors, DwellingId,
            deductible: new Deductible(DeductibleType.Fixed, deductible, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE"),
            limits: [new Limit(LimitScope.SumInsured, 18000m, new DerivedFrom("PROP_A", 10m))]);

    internal static CoverageSelection PropertyLiability() =>
        Selection("PROP_E", "E_300", NoFactors, null, limits: [new Limit(LimitScope.PerOccurrence, 300000m)]);

    internal static CoverageSelection Selection(
        string coverageCode,
        string? limitSetKey,
        IReadOnlyDictionary<string, FactorValue> factors,
        Guid? objectId = null,
        Deductible? deductible = null,
        params Limit[] limits) => new()
        {
            CoverageCode = coverageCode,
            ObjectId = objectId,
            LimitSetKey = limitSetKey,
            Deductible = deductible,
            Limits = limits,
            FactorValues = factors,
        };

    private static readonly string[] LiabilityAndDamage =
    [
        "AUTO_LIAB_BI", "AUTO_LIAB_PD", "AUTO_MEDPAY", "AUTO_COMP", "AUTO_COLL",
    ];

    private static readonly string[] EveryCoverage = ["*"];

    private static CoverageDefinition Coverage(
        string code,
        string label,
        CoverageCategory category,
        decimal rate,
        IReadOnlyList<LimitSet> limitSets,
        IReadOnlyList<DeductibleOption>? deductibles = null,
        ExposureBasis basis = ExposureBasis.PerVehicleYear,
        RateType rateType = RateType.Flat,
        bool mandatory = false,
        CoverageScope scope = CoverageScope.PerObject) => new()
        {
            Code = code,
            Label = label,
            Category = category,
            Scope = scope,
            Basis = basis,
            Rate = new Rate(rateType, rate),
            LimitSets = limitSets,
            Deductibles = deductibles ?? [],
            Mandatory = mandatory,
        };

    private static FactorDefinition Named(
        string code,
        string label,
        string source,
        IReadOnlyList<string> appliesTo,
        params (string Key, decimal Multiplier)[] bands) => new()
        {
            Code = code,
            Label = label,
            Kind = FactorKind.Choice,
            Source = source,
            AppliesTo = appliesTo,
            Bands = [.. bands.Select((band, index) => new FactorBand(band.Key, $"{label} {index + 1}", null, null, band.Multiplier))],
        };

    private static FactorDefinition Ranged(
        string code,
        string label,
        string source,
        IReadOnlyList<string> appliesTo,
        params (decimal? Min, decimal? Max, decimal Multiplier)[] bands) => new()
        {
            Code = code,
            Label = label,
            Kind = FactorKind.Range,
            Source = source,
            AppliesTo = appliesTo,
            Bands = [.. bands.Select((band, index) => new FactorBand($"{code}_{index + 1}", $"{label} {index + 1}", band.Min, band.Max, band.Multiplier))],
        };

    private static LimitEntry Person(decimal amount) => new(LimitScope.PerPerson, amount);

    private static LimitEntry Accident(decimal amount) => new(LimitScope.PerAccident, amount);

    private static LimitEntry Occurrence(decimal amount) => new(LimitScope.PerOccurrence, amount);

    private static LimitEntry Day(decimal amount) => new(LimitScope.PerDay, amount);

    private static LimitEntry Insured() => new(LimitScope.SumInsured, 0m);

    private static DeductibleOption Fixed(decimal amount, decimal multiplier) =>
        new(Group: null, DeductibleType.Fixed, amount, DeductibleBasis.PerClaim, multiplier);

    private static DeductibleOption BaseDeductible(decimal amount, decimal multiplier) =>
        new("BASE_DEDUCTIBLE", DeductibleType.Fixed, amount, DeductibleBasis.PerClaim, multiplier);
}
