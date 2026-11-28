using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests;

/// <summary>
/// A complete quote of a line, written through the same use cases the wizard calls.
/// </summary>
/// <remarks>
/// The critical path of the card: a party, a subject, the coverages of the line with their limits and
/// deductibles, every underwriting answer, and the premium that follows. A test drives this path to a bound
/// and issued policy and to the document of it, so the numbers it asserts are the numbers the wizard shows.
/// </remarks>
internal static class QuoteFlow
{
    private static readonly Guid InsuredId = Guid.Parse("b1d4e2f6-0a37-4c85-9e11-7c3a5d9b2f68");
    private static readonly Guid VehicleId = Guid.Parse("e5a9c318-6f42-4b7d-8c05-1d9e3a7b6c24");
    private static readonly Guid LocationId = Guid.Parse("6c2d8e14-3f57-4a90-b6d1-84e2f0a9c735");
    private static readonly Guid TripId = Guid.Parse("0b7f3a52-9c41-4d1e-8a6f-2d5c7e9b1f03");

    /// <summary>Starts the line and fills the draft of it.</summary>
    /// <param name="session">The session of the wizard.</param>
    /// <param name="lobCode">The line code.</param>
    internal static void Complete(WizardSession session, string lobCode)
    {
        AssertSuccess(session.Start(lobCode));

        switch (lobCode)
        {
            case "LOB_AUTO":
                Auto(session);
                break;
            case "LOB_PROPERTY":
                Property(session);
                break;
            case "LOB_TRAVEL":
                Travel(session);
                break;
            default:
                throw new AssertFailedException($"{lobCode} is not a line the flow knows.");
        }
    }

    /// <summary>A personal auto quote with seven coverages.</summary>
    private static void Auto(WizardSession session)
    {
        AssertSuccess(session.SaveParty(new Party
        {
            PartyId = InsuredId,
            Type = PartyType.Individual,
            Roles = PartyRoles.NamedInsured | PartyRoles.Driver,
            FullName = "Anna Berzina",
            Identifier = "PC-000000001",
            DateOfBirth = new DateOnly(1992, 3, 14),
            Email = "anna.berzina@example.com",
            Phone = "+37120000000",
            Address = new Address("LV", "Riga", "Brivibas iela 12, apartment 4", "LV-1010"),
            LicenseNumber = "LV-0000001",
            LicenseCountry = "LV",
            LicenseSince = new DateOnly(2014, 6, 1),
        }));

        AssertSuccess(session.SaveObject(new Vehicle
        {
            ObjectId = VehicleId,
            ExternalRef = "JTDBR32E720123456",
            SumInsured = 25000m,
            Vin = "JTDBR32E720123456",
            Make = "Toyota",
            Model = "Corolla",
            Year = 2021,
            Fuel = FuelType.Petrol,
            CostNew = 28000m,
            MarketValue = 25000m,
            PurchaseDate = new DateOnly(2021, 4, 10),
            Plate = "LV-1234",
            Usage = VehicleUsage.Commute,
            AnnualMileage = 15000,
            SafetyDevices = SafetyDevices.Full,
            AntiTheft = true,
        }));

        LineDefinition line = Line(session);
        Select(session, line, "AUTO_LIAB_BI", "BI_300_600");
        Select(session, line, "AUTO_LIAB_PD", "PD_100");
        Select(session, line, "AUTO_MEDPAY", "MP_10");
        Select(session, line, "AUTO_COMP", "COMP_ACV", 300m);
        Select(session, line, "AUTO_COLL", "COLL_ACV", 300m);
        Select(session, line, "AUTO_TOWING", "TOW_250");
        Select(session, line, "AUTO_RENTAL", "RENT_25");

        Answer(session, "Q_AUTO_PRIOR_INSURANCE", new TextValue("PRIOR_YES"));
        Answer(session, "Q_AUTO_USAGE", new TextValue("COMMUTE"));
        Answer(session, "Q_AUTO_ANNUAL_MILEAGE", new NumberValue(15000m));
        Answer(session, "Q_AUTO_COMMUTE_KM", new NumberValue(20m));
        Answer(session, "Q_AUTO_GARAGING", new TextValue("RIGA"));
        Answer(session, "Q_AUTO_PRIMARY_DRIVER", new PartyReferenceValue(InsuredId));
        Answer(session, "Q_AUTO_HOUSEHOLD_DRIVERS", new PartyListValue([]));
        Answer(session, "Q_AUTO_OWNERSHIP", new TextValue("OWNED"));
        Answer(session, "Q_AUTO_VEHICLE_MODS", new BooleanValue(false));
        Answer(session, "Q_AUTO_BUSINESS_USE", new BooleanValue(false));
        Answer(session, "Q_AUTO_PRIOR_LOSSES", new NumberValue(0m));
        Answer(session, "Q_AUTO_VIOLATIONS", new TextValue("NONE"));
        Answer(session, "Q_AUTO_LICENSE_STATUS", new BooleanValue(true));
    }

    /// <summary>A homeowners quote with the five coverages of a dwelling.</summary>
    private static void Property(WizardSession session)
    {
        AssertSuccess(session.SaveParty(new Party
        {
            PartyId = InsuredId,
            Type = PartyType.Individual,
            Roles = PartyRoles.NamedInsured,
            FullName = "Janis Ozols",
            Identifier = "PC-000000002",
            DateOfBirth = new DateOnly(1978, 11, 2),
            Email = "janis.ozols@example.com",
            Phone = "+37120000001",
            Address = new Address("LV", "Riga", "Tallinas iela 4", "LV-1001"),
        }));

        AssertSuccess(session.SetForm(PolicyForm.Ho3));

        AssertSuccess(session.SaveObject(new PropertyLocation
        {
            ObjectId = LocationId,
            SumInsured = 180000m,
            ConstructionType = ConstructionType.Masonry,
            YearBuilt = 1991,
            ProtectionClass = 4,
            Occupancy = Occupancy.Owner,
            Usage = PropertyUsage.Primary,
            ReplacementCost = 180000m,
            ContentsValue = 40000m,
            RoofType = "Tiles",
            RoofAge = 10,
            LivingAreaSqm = 120,
            Security = AlarmType.Monitored,
            LeakProtection = true,
            HasPool = false,
            HasFuelTank = false,
            FloodZone = FloodZone.No,
            InsuranceToValuePercent = 90m,
            Address = new Address("LV", "Riga", "Tallinas iela 4", "LV-1001"),
        }));

        LineDefinition line = Line(session);
        Select(session, line, "PROP_A", "A_SUM", 300m);
        Select(session, line, "PROP_B", "B_10", 300m);
        Select(session, line, "PROP_C", "C_50", 300m);
        Select(session, line, "PROP_D", "D_20", 300m);
        Select(session, line, "PROP_E", "E_300");

        Answer(session, "Q_PROP_OCCUPANCY", new TextValue("OWNER"));
        Answer(session, "Q_PROP_USAGE", new TextValue("PRIMARY"));
        Answer(session, "Q_PROP_YEAR_BUILT", new NumberValue(1991m));
        Answer(session, "Q_PROP_CONSTRUCTION", new TextValue("MASONRY"));
        Answer(session, "Q_PROP_ROOF", new NumberValue(10m));
        Answer(session, "Q_PROP_LEAK", new TextValue("YES"));
        Answer(session, "Q_PROP_KNOWN_LEAKS", new BooleanValue(false));
        Answer(session, "Q_PROP_BUSINESS_ON_PREMISES", new BooleanValue(false));
        Answer(session, "Q_PROP_POOL", new TextValue("NO"));
        Answer(session, "Q_PROP_FUEL_TANK", new TextValue("NO"));
        Answer(session, "Q_PROP_ALARM", new TextValue("ALARM_MONITORED"));
        Answer(session, "Q_PROP_FLOOD_ZONE", new TextValue("NO"));
        Answer(session, "Q_PROP_PRIOR_CLAIMS", new NumberValue(0m));
        Answer(session, "Q_PROP_PRIOR_DECLINE", new BooleanValue(false));
    }

    /// <summary>A travel quote: ten days in Spain, one traveller, the standard plan.</summary>
    private static void Travel(WizardSession session)
    {
        AssertSuccess(session.SaveParty(new Party
        {
            PartyId = InsuredId,
            Type = PartyType.Individual,
            Roles = PartyRoles.NamedInsured,
            FullName = "Anna Berzina",
            Identifier = "PC-000000001",
            DateOfBirth = new DateOnly(1985, 4, 21),
            Email = "anna.berzina@example.com",
            Phone = "+37120000000",
            Address = new Address("LV", "Riga", "Brivibas iela 12", "LV-1010"),
        }));

        AssertSuccess(session.SaveObject(new Trip
        {
            ObjectId = TripId,
            SumInsured = 2600m,
            DestinationCountries = ["ES"],
            StartDate = new DateOnly(2027, 5, 1),
            EndDate = new DateOnly(2027, 5, 10),
            TripCost = 2600m,
            TripType = TripType.OneTrip,
            Purpose = TripPurpose.Tourism,
            HasCruise = false,
            Activities = SportLevel.None,
            TravellerPartyIds = [InsuredId],
        }));

        LineDefinition line = Line(session);
        Select(session, line, "TRV_MED", "MED_100", 50m);
        Select(session, line, "TRV_EVAC", "EVAC_500");
        Select(session, line, "TRV_CANCEL", "CANCEL_TRIP_COST");
        Select(session, line, "TRV_BAGGAGE", "BAG_2", 50m);
        Select(session, line, "TRV_LIAB", "LIAB_100");
        Select(session, line, "TRV_AD_D", "AD_D_50");

        Answer(session, "Q_TRV_DESTINATION", new TextListValue(["ES"]));
        Answer(session, "Q_TRV_DATES", new DateRangeValue(new DateOnly(2027, 5, 1), new DateOnly(2027, 5, 10)));
        Answer(session, "Q_TRV_TRIP_COST", new NumberValue(2600m));
        Answer(session, "Q_TRV_TRAVELLERS", new PartyListValue([InsuredId]));
        Answer(session, "Q_TRV_PLAN", new TextValue("PLAN_STANDARD"));
        Answer(session, "Q_TRV_PREEXISTING", new TextValue("PREEX_STANDARD"));
        Answer(session, "Q_TRV_ACTIVITIES", new TextValue("SPORT_NO"));
        Answer(session, "Q_TRV_PURPOSE", new TextValue("TOURISM"));
        Answer(session, "Q_TRV_CRUISE", new BooleanValue(false));
        Answer(session, "Q_TRV_PRIOR_CLAIMS", new NumberValue(0m));
    }

    /// <summary>The line of the session, or a failed assertion.</summary>
    private static LineDefinition Line(WizardSession session) =>
        session.Line ?? throw new AssertFailedException("The session holds no line.");

    /// <summary>Selects a coverage with a limit set and, where the coverage offers one, a deductible amount.</summary>
    private static void Select(WizardSession session, LineDefinition line, string coverageCode, string limitSetKey, decimal? deductibleAmount = null)
    {
        CoverageDefinition definition = line.FindCoverage(coverageCode)
            ?? throw new AssertFailedException($"{coverageCode} is not a coverage of {line.Code}.");

        DeductibleOption? deductible = deductibleAmount is { } amount
            ? definition.Deductibles.First(option => option.Amount == amount)
            : null;

        AssertSuccess(session.SelectCoverage(coverageCode, limitSetKey, deductible, selected: true));
    }

    /// <summary>Records an answer.</summary>
    private static void Answer(WizardSession session, string questionCode, UnderwritingValue value) =>
        AssertSuccess(session.Answer(questionCode, value));

    /// <summary>A failed operation is a failed assertion, with the reason of the failure.</summary>
    private static void AssertSuccess(Result result) =>
        Assert.IsTrue(result.IsSuccess, result.Error?.ToString() ?? "The operation failed without a reason.");
}
