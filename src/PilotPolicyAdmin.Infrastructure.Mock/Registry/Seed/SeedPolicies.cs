using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Infrastructure.Mock.Registry.Seed;

/// <summary>
/// The policies the pilot ships with: a small book of three lines, written only when the registry is empty
/// (docs/phase2-domain.md §5).
/// </summary>
/// <remarks>
/// <para>
/// The book is the point of the seed: a registry a reader can open on the first day shows a policy in
/// force, one that is not yet effective, one that has been amended and one that has been cancelled, so the
/// list, the version chain and the journal are exercised from the first load. A single draft is not a
/// registry.
/// </para>
/// <para>
/// The dates are relative to the day the store is seeded, so the book reads as live whenever the pilot is
/// opened; the coverages, the limits and the answers are the ones the catalog of the line publishes, and
/// every content is replayed and priced on the way in, so a catalog change that would make this data
/// invalid fails the seeding test instead of a reader's first page.
/// </para>
/// </remarks>
internal static class SeedPolicies
{
    /// <summary>The seeded policies, as of a day.</summary>
    /// <param name="today">The day the registry is seeded on.</param>
    internal static IReadOnlyList<SeedPolicy> For(DateOnly today) =>
    [
        PrivateMotorsInForce(today),
        PrivateMotorsAmended(today),
        HomeownersCancelled(today),
        TravelInForce(today),
        TravelNotYetEffective(today),
    ];

    /// <summary>A motor policy issued four months ago, unamended: the plain reading of a policy in force.</summary>
    private static SeedPolicy PrivateMotorsInForce(DateOnly today)
    {
        Guid insuredId = Guid.Parse("2f4a6c19-7d3e-4b58-9a10-5c8e2d7b41a6");
        Guid vehicleId = Guid.Parse("8e13b507-2c9a-4d61-b7f4-903a5e8d2c17");
        DateTimeOffset quoted = Moment(today.AddDays(-124), 9, 10);

        return new SeedPolicy
        {
            PolicyId = Guid.Parse("a1c5e8d2-4b06-47f9-8c3a-6d21b0e94f57"),
            Sequence = 101,
            LobCode = "LOB_AUTO",
            EffectiveDate = today.AddDays(-120),
            ExpirationDate = today.AddDays(-120).AddYears(1),
            CreatedAt = quoted,
            BoundAt = quoted.AddDays(1).AddHours(1),
            IssuedAt = quoted.AddDays(1).AddHours(2),
            Content = new PolicyContent
            {
                Parties =
                [
                    new Party
                    {
                        PartyId = insuredId,
                        Type = PartyType.Individual,
                        Roles = PartyRoles.NamedInsured | PartyRoles.Driver,
                        FullName = "Anna Ozola",
                        Identifier = "110585-12345",
                        DateOfBirth = new DateOnly(1985, 5, 11),
                        Email = "anna.ozola@example.com",
                        Phone = "+37120000011",
                        Address = new Address("LV", "Riga", "Brivibas iela 41, apartment 12", "LV-1010"),
                        LicenseNumber = "LV-0000111",
                        LicenseCountry = "LV",
                        LicenseSince = new DateOnly(2004, 6, 1),
                    },
                ],
                Objects =
                [
                    new Vehicle
                    {
                        ObjectId = vehicleId,
                        ExternalRef = "WVWZZZ3CZKE000001",
                        SumInsured = 18000m,
                        Vin = "WVWZZZ3CZKE000001",
                        Make = "Volkswagen",
                        Model = "Passat",
                        Year = 2019,
                        Fuel = FuelType.Petrol,
                        CostNew = 21000m,
                        MarketValue = 18000m,
                        PurchaseDate = new DateOnly(2019, 6, 20),
                        Plate = "LV-4821",
                        Usage = VehicleUsage.Commute,
                        AnnualMileage = 15000,
                        SafetyDevices = SafetyDevices.Full,
                        AntiTheft = true,
                    },
                ],
                Coverages =
                [
                    Coverage("A1A2A3A4-0001-4000-8000-000000000001", "AUTO_LIAB_BI", CoverageCategory.Liability, vehicleId,
                        new Limit(LimitScope.PerPerson, 300000m), new Limit(LimitScope.PerAccident, 600000m)),
                    Coverage("A1A2A3A4-0002-4000-8000-000000000002", "AUTO_LIAB_PD", CoverageCategory.Liability, vehicleId,
                        new Limit(LimitScope.PerAccident, 100000m)),
                    Coverage("A1A2A3A4-0003-4000-8000-000000000003", "AUTO_MEDPAY", CoverageCategory.Medical, vehicleId,
                        new Limit(LimitScope.PerPerson, 10000m)),
                    Coverage("A1A2A3A4-0004-4000-8000-000000000004", "AUTO_COMP", CoverageCategory.Property, vehicleId,
                            new Limit(LimitScope.SumInsured, 18000m))
                        with { Deductibles = [new Deductible(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim)] },
                    Coverage("A1A2A3A4-0005-4000-8000-000000000005", "AUTO_COLL", CoverageCategory.Property, vehicleId,
                            new Limit(LimitScope.SumInsured, 18000m))
                        with { Deductibles = [new Deductible(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim)] },
                    Coverage("A1A2A3A4-0006-4000-8000-000000000006", "AUTO_TOWING", CoverageCategory.Assistance, vehicleId,
                        new Limit(LimitScope.PerOccurrence, 250m)),
                    Coverage("A1A2A3A4-0007-4000-8000-000000000007", "AUTO_RENTAL", CoverageCategory.Assistance, vehicleId,
                        new Limit(LimitScope.PerDay, 25m)),
                ],
                Answers = MotorAnswers(insuredId, vehicleId, "COMMUTE", 20m),
            },
        };
    }

    /// <summary>A motor policy of seven months with one endorsement: the chain of two versions of a policy in force.</summary>
    private static SeedPolicy PrivateMotorsAmended(DateOnly today)
    {
        Guid insuredId = Guid.Parse("6d92c0b4-1e58-4a37-8b65-2f7c93a15d08");
        Guid vehicleId = Guid.Parse("4b7e2c95-8a13-4f60-9d28-c5e19b7f0342");
        Guid liabilityCoverageId = Guid.Parse("B1B2B3B4-0002-4000-8000-000000000002");
        DateTimeOffset quoted = Moment(today.AddDays(-204), 10, 25);

        PolicyContent lowered = new()
        {
            Parties =
            [
                new Party
                {
                    PartyId = insuredId,
                    Type = PartyType.Individual,
                    Roles = PartyRoles.NamedInsured | PartyRoles.Driver,
                    FullName = "Juris Berzins",
                    Identifier = "220188-23456",
                    DateOfBirth = new DateOnly(1988, 2, 9),
                    Email = "juris.berzins@example.com",
                    Phone = "+37120000012",
                    Address = new Address("LV", "Jelgava", "Liela iela 7", "LV-3001"),
                    LicenseNumber = "LV-0000222",
                    LicenseCountry = "LV",
                    LicenseSince = new DateOnly(2007, 9, 15),
                },
            ],
            Objects =
            [
                new Vehicle
                {
                    ObjectId = vehicleId,
                    ExternalRef = "JTMBR32E720123457",
                    SumInsured = 25000m,
                    Vin = "JTMBR32E720123457",
                    Make = "Toyota",
                    Model = "RAV4",
                    Year = 2021,
                    Fuel = FuelType.Hybrid,
                    CostNew = 32000m,
                    MarketValue = 25000m,
                    PurchaseDate = new DateOnly(2021, 3, 2),
                    Plate = "LV-7734",
                    Usage = VehicleUsage.Commute,
                    AnnualMileage = 15000,
                    SafetyDevices = SafetyDevices.Full,
                    AntiTheft = true,
                },
            ],
            Coverages =
            [
                Coverage("B1B2B3B4-0001-4000-8000-000000000001", "AUTO_LIAB_BI", CoverageCategory.Liability, vehicleId,
                    new Limit(LimitScope.PerPerson, 300000m), new Limit(LimitScope.PerAccident, 600000m)),
                Coverage("B1B2B3B4-0002-4000-8000-000000000002", "AUTO_LIAB_PD", CoverageCategory.Liability, vehicleId,
                    new Limit(LimitScope.PerAccident, 100000m)),
                Coverage("B1B2B3B4-0003-4000-8000-000000000003", "AUTO_MEDPAY", CoverageCategory.Medical, vehicleId,
                    new Limit(LimitScope.PerPerson, 10000m)),
                Coverage("B1B2B3B4-0004-4000-8000-000000000004", "AUTO_COMP", CoverageCategory.Property, vehicleId,
                        new Limit(LimitScope.SumInsured, 25000m))
                    with { Deductibles = [new Deductible(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim)] },
                Coverage("B1B2B3B4-0005-4000-8000-000000000005", "AUTO_COLL", CoverageCategory.Property, vehicleId,
                        new Limit(LimitScope.SumInsured, 25000m))
                    with { Deductibles = [new Deductible(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim)] },
                Coverage("B1B2B3B4-0006-4000-8000-000000000006", "AUTO_TOWING", CoverageCategory.Assistance, vehicleId,
                    new Limit(LimitScope.PerOccurrence, 250m)),
                Coverage("B1B2B3B4-0007-4000-8000-000000000007", "AUTO_RENTAL", CoverageCategory.Assistance, vehicleId,
                    new Limit(LimitScope.PerDay, 25m)),
            ],
            Answers = MotorAnswers(insuredId, vehicleId, "COMMUTE", 20m),
        };

        PolicyContent raised = lowered with
        {
            Coverages =
            [
                .. lowered.Coverages.Select(coverage => coverage.CoverageId == liabilityCoverageId
                    ? coverage with { Limits = [new Limit(LimitScope.PerAccident, 200000m)] }
                    : coverage),
            ],
        };

        return new SeedPolicy
        {
            PolicyId = Guid.Parse("c7f0b3a8-52d6-4e19-8a47-1b93d5c60e28"),
            Sequence = 102,
            LobCode = "LOB_AUTO",
            EffectiveDate = today.AddDays(-200),
            ExpirationDate = today.AddDays(-200).AddYears(1),
            CreatedAt = quoted,
            BoundAt = quoted.AddDays(1).AddHours(1),
            IssuedAt = quoted.AddDays(1).AddHours(2),
            Content = lowered,
            Endorsement = new SeedEndorsement
            {
                ChangeType = EndorsementChangeType.Limit,
                Action = EndorsementAction.Modify,
                TargetId = liabilityCoverageId,
                Description = "Property damage liability raised from 100 000 to 200 000.",
                Reason = PolicyChangeReason.InsuredRequest,
                Content = raised,
            },
        };
    }

    /// <summary>A homeowners policy cancelled a while after it started: cover ended, the record stayed.</summary>
    private static SeedPolicy HomeownersCancelled(DateOnly today)
    {
        Guid insuredId = Guid.Parse("dc4a0f51-3b82-4e97-a05c-7d18f6b2e493");
        Guid locationId = Guid.Parse("0a5f7d24-9c63-4b18-8e70-2f4d19c6a8b5");
        DateTimeOffset quoted = Moment(today.AddDays(-304), 11, 5);

        PolicyContent content = new()
        {
            Parties =
            [
                new Party
                {
                    PartyId = insuredId,
                    Type = PartyType.Individual,
                    Roles = PartyRoles.NamedInsured,
                    FullName = "Marta Kalnina",
                    Identifier = "070379-34567",
                    DateOfBirth = new DateOnly(1979, 3, 7),
                    Email = "marta.kalnina@example.com",
                    Phone = "+37120000013",
                    Address = new Address("LV", "Riga", "Valnu iela 8", "LV-1050"),
                },
            ],
            Objects =
            [
                new PropertyLocation
                {
                    ObjectId = locationId,
                    SumInsured = 160000m,
                    ConstructionType = ConstructionType.Masonry,
                    YearBuilt = 2005,
                    ProtectionClass = 3,
                    Occupancy = Occupancy.Owner,
                    Usage = PropertyUsage.Primary,
                    ReplacementCost = 160000m,
                    ContentsValue = 35000m,
                    RoofType = "Tiles",
                    RoofAge = 5,
                    LivingAreaSqm = 95,
                    Security = AlarmType.Monitored,
                    LeakProtection = true,
                    HasPool = false,
                    HasFuelTank = false,
                    FloodZone = FloodZone.No,
                    InsuranceToValuePercent = 90m,
                    Address = new Address("LV", "Riga", "Valnu iela 8", "LV-1050"),
                },
            ],
            Coverages =
            [
                Coverage("C1C2C3C4-0001-4000-8000-000000000001", "PROP_A", CoverageCategory.Property, locationId,
                        new Limit(LimitScope.SumInsured, 160000m))
                    with { Deductibles = [BaseDeductible] },
                Coverage("C1C2C3C4-0002-4000-8000-000000000002", "PROP_B", CoverageCategory.Property, locationId,
                        new Limit(LimitScope.SumInsured, 16000m, new DerivedFrom("PROP_A", 10m)))
                    with { Deductibles = [BaseDeductible] },
                Coverage("C1C2C3C4-0003-4000-8000-000000000003", "PROP_C", CoverageCategory.Property, locationId,
                        new Limit(LimitScope.SumInsured, 80000m, new DerivedFrom("PROP_A", 50m)))
                    with { Deductibles = [BaseDeductible] },
                Coverage("C1C2C3C4-0004-4000-8000-000000000004", "PROP_D", CoverageCategory.Property, locationId,
                        new Limit(LimitScope.SumInsured, 32000m, new DerivedFrom("PROP_A", 20m)))
                    with { Deductibles = [BaseDeductible] },
                Coverage("C1C2C3C4-0005-4000-8000-000000000005", "PROP_E", CoverageCategory.Liability, null,
                    new Limit(LimitScope.PerOccurrence, 300000m)),
            ],
            Answers = HomeownersAnswers(2005, 5),
        };

        return new SeedPolicy
        {
            PolicyId = Guid.Parse("5c31b84f-e07d-4a26-9163-8b45d2f7e01c"),
            Sequence = 103,
            LobCode = "LOB_PROPERTY",
            EffectiveDate = today.AddDays(-300),
            ExpirationDate = today.AddDays(-300).AddYears(1),
            CreatedAt = quoted,
            BoundAt = quoted.AddDays(1).AddHours(1),
            IssuedAt = quoted.AddDays(1).AddHours(2),
            Form = PolicyForm.Ho3,
            Content = content,
            Cancellation = new SeedCancellation
            {
                Reason = PolicyChangeReason.InsuredRequest,
                Description = "Cancelled at the insured's request.",
            },
        };
    }

    /// <summary>A travel policy of a trip that has not started yet: cover in force, the trip ahead.</summary>
    private static SeedPolicy TravelInForce(DateOnly today)
    {
        Guid travellerId = Guid.Parse("1b6e4a92-0d57-4c38-8f21-6a93e5b7d204");
        Guid tripId = Guid.Parse("7d0c5e38-4a91-4b62-9e15-3c8a71d5f9b6");
        DateTimeOffset quoted = Moment(today.AddDays(-6), 15, 40);
        DateOnly start = today.AddDays(40);

        return new SeedPolicy
        {
            PolicyId = Guid.Parse("e93d61a7-8f04-4b25-9c78-2a5e17d3b640"),
            Sequence = 104,
            LobCode = "LOB_TRAVEL",
            EffectiveDate = today.AddDays(-5),
            ExpirationDate = today.AddDays(60),
            CreatedAt = quoted,
            BoundAt = quoted.AddHours(1),
            IssuedAt = quoted.AddHours(2),
            Content = Travel(start, 2100m, "ES", "Elina Liepa", travellerId, tripId),
        };
    }

    /// <summary>A travel policy bought for a trip next month: a policy the registry reads as not yet effective.</summary>
    private static SeedPolicy TravelNotYetEffective(DateOnly today)
    {
        Guid travellerId = Guid.Parse("35a7c1e0-6b49-4d83-91f2-0e7b48c6a315");
        Guid tripId = Guid.Parse("b8062f4d-3e17-4a95-8c0d-51f9e2a37b48");
        DateTimeOffset quoted = Moment(today.AddDays(-1), 13, 20);
        DateOnly start = today.AddDays(20);

        return new SeedPolicy
        {
            PolicyId = Guid.Parse("9f278d53-0c61-4e8a-b437-5d1a90e26fbc"),
            Sequence = 105,
            LobCode = "LOB_TRAVEL",
            EffectiveDate = today.AddDays(18),
            ExpirationDate = today.AddDays(32),
            CreatedAt = quoted,
            BoundAt = quoted.AddHours(1),
            IssuedAt = quoted.AddHours(2),
            Content = Travel(start, 1800m, "IT", "Toms Zvaigzne", travellerId, tripId, "PLAN_PLUS"),
        };
    }

    /// <summary>The base deductible the homeowners coverages of the pilot share.</summary>
    private static Deductible BaseDeductible { get; } =
        new(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE");

    /// <summary>A coverage of the catalog, with its limits and the object it insures.</summary>
    private static Coverage Coverage(
        string coverageId,
        string code,
        CoverageCategory category,
        Guid? objectId,
        params Limit[] limits) => new()
    {
        CoverageId = Guid.Parse(coverageId),
        Code = code,
        Category = category,
        Scope = objectId is null ? CoverageScope.PerPolicy : CoverageScope.PerObject,
        ObjectId = objectId,
        Limits = limits,
    };

    /// <summary>The underwriting answers of a private motor policy.</summary>
    private static IReadOnlyList<UnderwritingAnswer> MotorAnswers(
        Guid insuredId,
        Guid vehicleId,
        string usage,
        decimal commuteKm) =>
    [
        Answer("Q_AUTO_PRIOR_INSURANCE", new TextValue("PRIOR_YES")),
        Answer("Q_AUTO_USAGE", new TextValue(usage)),
        Answer("Q_AUTO_ANNUAL_MILEAGE", new NumberValue(15000m)),
        Answer("Q_AUTO_COMMUTE_KM", new NumberValue(commuteKm)),
        Answer("Q_AUTO_GARAGING", new TextValue("RIGA")),
        Answer("Q_AUTO_PRIMARY_DRIVER", new PartyReferenceValue(insuredId), partyId: insuredId, objectId: vehicleId),
        Answer("Q_AUTO_HOUSEHOLD_DRIVERS", new PartyListValue([])),
        Answer("Q_AUTO_OWNERSHIP", new TextValue("OWNED")),
        Answer("Q_AUTO_VEHICLE_MODS", new BooleanValue(false)),
        Answer("Q_AUTO_BUSINESS_USE", new BooleanValue(false)),
        Answer("Q_AUTO_PRIOR_LOSSES", new NumberValue(0m)),
        Answer("Q_AUTO_VIOLATIONS", new TextValue("NONE")),
        Answer("Q_AUTO_LICENSE_STATUS", new BooleanValue(true)),
    ];

    /// <summary>The underwriting answers of a homeowners policy.</summary>
    private static IReadOnlyList<UnderwritingAnswer> HomeownersAnswers(int yearBuilt, int roofAge) =>
    [
        Answer("Q_PROP_OCCUPANCY", new TextValue("OWNER")),
        Answer("Q_PROP_USAGE", new TextValue("PRIMARY")),
        Answer("Q_PROP_YEAR_BUILT", new NumberValue(yearBuilt)),
        Answer("Q_PROP_CONSTRUCTION", new TextValue("MASONRY")),
        Answer("Q_PROP_ROOF", new NumberValue(roofAge)),
        Answer("Q_PROP_LEAK", new TextValue("YES")),
        Answer("Q_PROP_KNOWN_LEAKS", new BooleanValue(false)),
        Answer("Q_PROP_BUSINESS_ON_PREMISES", new BooleanValue(false)),
        Answer("Q_PROP_POOL", new TextValue("NO")),
        Answer("Q_PROP_FUEL_TANK", new TextValue("NO")),
        Answer("Q_PROP_ALARM", new TextValue("ALARM_MONITORED")),
        Answer("Q_PROP_FLOOD_ZONE", new TextValue("NO")),
        Answer("Q_PROP_PRIOR_CLAIMS", new NumberValue(0m)),
        Answer("Q_PROP_PRIOR_DECLINE", new BooleanValue(false)),
    ];

    /// <summary>A travel policy: one trip of ten days, one traveller, the six coverages of the line.</summary>
    private static PolicyContent Travel(
        DateOnly start,
        decimal tripCost,
        string country,
        string travellerName,
        Guid travellerId,
        Guid tripId,
        string plan = "PLAN_STANDARD")
    {
        DateOnly end = start.AddDays(9);

        return new PolicyContent
        {
            Parties =
            [
                new Party
                {
                    PartyId = travellerId,
                    Type = PartyType.Individual,
                    Roles = PartyRoles.NamedInsured,
                    FullName = travellerName,
                    Identifier = "290985-45678",
                    DateOfBirth = new DateOnly(1985, 9, 29),
                    Email = "traveller@example.com",
                    Phone = "+37120000015",
                    Address = new Address("LV", "Riga", "Krisjana Barona iela 22", "LV-1011"),
                },
            ],
            Objects =
            [
                new Trip
                {
                    ObjectId = tripId,
                    SumInsured = tripCost,
                    DestinationCountries = [country],
                    StartDate = start,
                    EndDate = end,
                    TripCost = tripCost,
                    TripType = TripType.OneTrip,
                    Purpose = TripPurpose.Tourism,
                    HasCruise = false,
                    Activities = SportLevel.None,
                    TravellerPartyIds = [travellerId],
                },
            ],
            Coverages =
            [
                Coverage("D1D2D3D4-0001-4000-8000-000000000001", "TRV_MED", CoverageCategory.Medical, tripId,
                        new Limit(LimitScope.PerPerson, 100000m))
                    with { Deductibles = [new Deductible(DeductibleType.Fixed, 50m, DeductibleBasis.PerClaim)] },
                Coverage("D1D2D3D4-0002-4000-8000-000000000002", "TRV_EVAC", CoverageCategory.Medical, tripId,
                    new Limit(LimitScope.PerPerson, 500000m)),
                Coverage("D1D2D3D4-0003-4000-8000-000000000003", "TRV_CANCEL", CoverageCategory.Financial, tripId,
                    new Limit(LimitScope.SumInsured, tripCost)),
                Coverage("D1D2D3D4-0004-4000-8000-000000000004", "TRV_BAGGAGE", CoverageCategory.Property, tripId,
                        new Limit(LimitScope.PerPerson, 2000m))
                    with { Deductibles = [new Deductible(DeductibleType.Fixed, 50m, DeductibleBasis.PerClaim)] },
                Coverage("D1D2D3D4-0005-4000-8000-000000000005", "TRV_LIAB", CoverageCategory.Liability, null,
                    new Limit(LimitScope.PerOccurrence, 100000m)),
                Coverage("D1D2D3D4-0006-4000-8000-000000000006", "TRV_AD_D", CoverageCategory.Medical, tripId,
                    new Limit(LimitScope.PerPerson, 50000m)),
            ],
            Answers =
            [
                Answer("Q_TRV_DESTINATION", new TextListValue([country])),
                Answer("Q_TRV_DATES", new DateRangeValue(start, end)),
                Answer("Q_TRV_TRIP_COST", new NumberValue(tripCost)),
                Answer("Q_TRV_TRAVELLERS", new PartyListValue([travellerId]), objectId: tripId),
                Answer("Q_TRV_PLAN", new TextValue(plan)),
                Answer("Q_TRV_PREEXISTING", new TextValue("PREEX_STANDARD")),
                Answer("Q_TRV_ACTIVITIES", new TextValue("SPORT_NO")),
                Answer("Q_TRV_PURPOSE", new TextValue("TOURISM")),
                Answer("Q_TRV_CRUISE", new BooleanValue(false)),
                Answer("Q_TRV_PRIOR_CLAIMS", new NumberValue(0m)),
            ],
        };
    }

    /// <summary>An answer to a question of the catalog version the line publishes.</summary>
    private static UnderwritingAnswer Answer(
        string questionCode,
        UnderwritingValue value,
        Guid? objectId = null,
        Guid? partyId = null) => new()
    {
        QuestionCode = questionCode,
        QuestionVersion = 1,
        ObjectId = objectId,
        PartyId = partyId,
        Value = value,
    };

    /// <summary>The moment of a day of the book, at a time of day.</summary>
    private static DateTimeOffset Moment(DateOnly day, int hour, int minute) =>
        new(day.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero);
}
