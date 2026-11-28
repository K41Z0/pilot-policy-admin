using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Tests.TestData;

/// <summary>
/// Three small line definitions, one per subject type, for the domain tests.
/// </summary>
/// <remarks>
/// These are not the tariff of the pilot: the rate and factor tables are the lines' own slices. They are
/// the smallest catalogs that exercise the rules — a choice between liability forms, a limit set with a
/// split limit, a limit taken from the object, a derived limit, a deductible group, and questions with a
/// referral, a decline, a threshold and a required coverage.
/// </remarks>
internal static class TestLines
{
    internal static LineDefinition Auto() => new()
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
                    new LimitSet("BI_100_200", "100 000 / 200 000",
                        [new LimitEntry(LimitScope.PerPerson, 100000m), new LimitEntry(LimitScope.PerAccident, 200000m)], 0.9000m),
                    new LimitSet("BI_300_600", "300 000 / 600 000",
                        [new LimitEntry(LimitScope.PerPerson, 300000m), new LimitEntry(LimitScope.PerAccident, 600000m)], 1.1500m),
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
                    new LimitSet("PD_100", "100 000", [new LimitEntry(LimitScope.PerAccident, 100000m)], 1.0000m),
                ],
            },
            new CoverageDefinition
            {
                Code = "AUTO_LIAB_CSL",
                Label = "Combined single limit",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 150m),
                LimitSets =
                [
                    new LimitSet("CSL_500", "500 000", [new LimitEntry(LimitScope.Aggregate, 500000m)], 1.0000m),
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
                LimitSets =
                [
                    new LimitSet("COLL_ACV", "Actual cash value", [new LimitEntry(LimitScope.SumInsured, 0m)], 1.0000m),
                ],
                Deductibles =
                [
                    new DeductibleOption(null, DeductibleType.Fixed, 150m, DeductibleBasis.PerClaim, 1.0000m),
                    new DeductibleOption(null, DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim, 0.9000m),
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
                    new LimitSet("TOW_250", "250 per occurrence", [new LimitEntry(LimitScope.PerOccurrence, 250m)], 1.0000m),
                ],
            },
        ],
        Requirements =
        [
            new CoverageRequirement("AUTO_LIABILITY_FORM",
            [
                ["AUTO_LIAB_BI", "AUTO_LIAB_PD"],
                ["AUTO_LIAB_CSL"],
            ]),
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
                    new QuestionEffect
                    {
                        Kind = QuestionEffectKind.Refer,
                        AnswerKey = "BUSINESS",
                        Reason = ErrorCode.Create("underwriting.commercial_use"),
                    },
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_ANNUAL_MILEAGE",
                Label = "Annual mileage",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_COMMUTE_KM",
                Label = "Distance to work",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                ShowWhen = new AnswerCondition("Q_AUTO_USAGE", ["COMMUTE", "BUSINESS"]),
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_PRIOR_LOSSES",
                Label = "Losses in the last three years",
                Version = 1,
                AnswerType = AnswerType.WholeNumber,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    new QuestionEffect
                    {
                        Kind = QuestionEffectKind.Refer,
                        MinimumValue = 3m,
                        Reason = ErrorCode.Create("underwriting.loss_history"),
                    },
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_BUSINESS_USE",
                Label = "Used for delivery or ride sharing?",
                Version = 1,
                AnswerType = AnswerType.YesNo,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    new QuestionEffect
                    {
                        Kind = QuestionEffectKind.Decline,
                        AnswerKey = "true",
                        Reason = ErrorCode.Create("underwriting.business_use"),
                    },
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_OWNERSHIP",
                Label = "Owned, leased or financed?",
                Version = 1,
                AnswerType = AnswerType.Choice,
                RequiredFrom = PolicyStatus.Bound,
                Options = ["OWNED", "LEASED", "FINANCED"],
                Effects =
                [
                    new QuestionEffect
                    {
                        Kind = QuestionEffectKind.RequireCoverage,
                        AnswerKey = "LEASED",
                        Target = "AUTO_COLL",
                    },
                    new QuestionEffect
                    {
                        Kind = QuestionEffectKind.RequireCoverage,
                        AnswerKey = "FINANCED",
                        Target = "AUTO_COLL",
                    },
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_AUTO_PRIMARY_DRIVER",
                Label = "Who is the main driver?",
                Version = 1,
                AnswerType = AnswerType.PartyReference,
                RequiredFrom = PolicyStatus.Bound,
            },
        ],
        RequiredWhenFinanced = ["AUTO_COLL"],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };

    internal static LineDefinition Property() => new()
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
                LimitSets = [new LimitSet("A_FULL", "Replacement cost", [new LimitEntry(LimitScope.SumInsured, 0m)], 1.0000m)],
                Deductibles =
                [
                    new DeductibleOption("BASE_DEDUCTIBLE", DeductibleType.Fixed, 150m, DeductibleBasis.PerClaim, 1.0000m),
                    new DeductibleOption("BASE_DEDUCTIBLE", DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim, 0.9300m),
                ],
                Mandatory = true,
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
                    new LimitSet("B_10", "10% of A", [new LimitEntry(LimitScope.SumInsured, 0m, new DerivedFrom("PROP_A", 10m))], 1.0000m),
                ],
                Deductibles =
                [
                    new DeductibleOption("BASE_DEDUCTIBLE", DeductibleType.Fixed, 150m, DeductibleBasis.PerClaim, 1.0000m),
                    new DeductibleOption("BASE_DEDUCTIBLE", DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim, 0.9300m),
                ],
            },
            new CoverageDefinition
            {
                Code = "PROP_E",
                Label = "E - Personal liability",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerPolicy,
                Basis = ExposureBasis.FlatPolicy,
                Rate = new Rate(RateType.Flat, 25m),
                LimitSets = [new LimitSet("E_300", "300 000", [new LimitEntry(LimitScope.PerOccurrence, 300000m)], 1.0000m)],
                Mandatory = true,
            },
        ],
    };

    internal static LineDefinition Travel() => new()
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
                    new LimitSet("MED_100", "100 000", [new LimitEntry(LimitScope.PerPerson, 100000m)], 1.0000m),
                    new LimitSet("MED_250", "250 000", [new LimitEntry(LimitScope.PerPerson, 250000m)], 1.2500m),
                ],
                Mandatory = true,
            },
            new CoverageDefinition
            {
                Code = "TRV_EVAC",
                Label = "Medical evacuation",
                Category = CoverageCategory.Medical,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerPersonTrip,
                Rate = new Rate(RateType.Flat, 10m),
                LimitSets =
                [
                    new LimitSet("EVAC_500", "500 000", [new LimitEntry(LimitScope.PerPerson, 500000m)], 1.0000m),
                ],
                Mandatory = true,
            },
        ],
        Questions =
        [
            new QuestionDefinition
            {
                Code = "Q_TRV_RESIDENCY",
                Label = "Country of residence",
                Version = 1,
                AnswerType = AnswerType.Country,
                RequiredFrom = PolicyStatus.Quote,
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_DESTINATION",
                Label = "Destinations",
                Version = 1,
                AnswerType = AnswerType.CountryList,
                RequiredFrom = PolicyStatus.Quote,
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_DATES",
                Label = "Dates of the trip",
                Version = 1,
                AnswerType = AnswerType.DateRange,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    new QuestionEffect
                    {
                        Kind = QuestionEffectKind.Refer,
                        MinimumValue = 90m,
                        Reason = ErrorCode.Create("underwriting.trip_duration"),
                    },
                ],
            },
            new QuestionDefinition
            {
                Code = "Q_TRV_TRAVELLERS",
                Label = "Travellers",
                Version = 1,
                AnswerType = AnswerType.PartyList,
                RequiredFrom = PolicyStatus.Quote,
                Effects =
                [
                    new QuestionEffect
                    {
                        Kind = QuestionEffectKind.Refer,
                        MinimumValue = 76m,
                        Reason = ErrorCode.Create("underwriting.traveller_age"),
                    },
                ],
            },
        ],
        MinimumPremium = 50m,
        Fees = [new FeeDefinition("POLICY_FEE", "Policy fee", 10m, Taxable: true)],
        TaxRate = 0m,
    };
}
