using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Tests.TestData;

/// <summary>
/// Drafts that satisfy the rules of their status, one per line of <see cref="TestLines"/>.
/// </summary>
/// <remarks>
/// A test builds a draft that is valid, breaks the one thing it is about, and asserts the finding. The
/// ids and moments are constants, so a test can name the entity it changes without searching for it.
/// </remarks>
internal static class TestDrafts
{
    internal static readonly DateTimeOffset Created = new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset Later = Created.AddHours(1);

    internal static readonly DateTimeOffset BindMoment = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    internal static readonly Guid PolicyId = Guid.Parse("3f1c0a5e-9b24-4c11-8f7a-6d2b0e5c9a41");

    internal static readonly Guid NamedInsuredId = Guid.Parse("b1d4e2f6-0a37-4c85-9e11-7c3a5d9b2f68");

    internal static readonly Guid CoDriverId = Guid.Parse("c2e5f3a7-1b48-4d96-af22-8d4b6e0c3a79");

    internal static readonly Guid VehicleId = Guid.Parse("e5a9c318-6f42-4b7d-8c05-1d9e3a7b6c24");

    internal static readonly Guid SecondVehicleId = Guid.Parse("f6b0d429-7a53-4c8e-9d16-2eaf4b8c7d35");

    internal static readonly Guid BodilyInjuryId = Guid.Parse("0a1b2c3d-0001-4e5f-8a9b-0c1d2e3f4a01");

    internal static readonly Guid PropertyDamageId = Guid.Parse("0a1b2c3d-0002-4e5f-8a9b-0c1d2e3f4a02");

    internal static readonly Guid CollisionId = Guid.Parse("0a1b2c3d-0003-4e5f-8a9b-0c1d2e3f4a03");

    internal static readonly Guid DwellingId = Guid.Parse("1b2c3d4e-0001-4f60-9bac-1d2e3f4a5b01");

    internal static readonly Guid DwellingCoverageId = Guid.Parse("1b2c3d4e-0004-4f60-9bac-1d2e3f4a5b04");

    internal static readonly Guid OtherStructuresId = Guid.Parse("1b2c3d4e-0002-4f60-9bac-1d2e3f4a5b02");

    internal static readonly Guid PersonalLiabilityId = Guid.Parse("1b2c3d4e-0003-4f60-9bac-1d2e3f4a5b03");

    internal static readonly Guid TripId = Guid.Parse("2c3d4e5f-0001-4061-8cbd-2e3f4a5b6c01");

    internal static readonly Guid TravelMedicalId = Guid.Parse("2c3d4e5f-0002-4061-8cbd-2e3f4a5b6c02");

    internal static readonly Guid TravelEvacuationId = Guid.Parse("2c3d4e5f-0003-4061-8cbd-2e3f4a5b6c03");

    internal static readonly DateOnly QuoteDate = new(2026, 11, 20);

    internal static readonly DateOnly EffectiveDate = new(2027, 1, 1);

    internal static readonly DateOnly ExpirationDate = new(2028, 1, 1);

    /// <summary>A quote of the given line that satisfies every rule of the quote status.</summary>
    internal static Policy AutoQuote(LineDefinition line)
    {
        Policy policy = Create(line, EffectiveDate, ExpirationDate);
        policy.SetParty(Individual(NamedInsuredId, PartyRoles.NamedInsured | PartyRoles.Driver), Later).ShouldSucceed();
        policy.SetObject(Vehicle(VehicleId), Later).ShouldSucceed();
        policy.SetCoverage(BodilyInjury(line), Later).ShouldSucceed();
        policy.SetCoverage(PropertyDamage(line), Later).ShouldSucceed();
        policy.Answer(line, "Q_AUTO_USAGE", new TextValue("COMMUTE")).ShouldSucceed();
        policy.Answer(line, "Q_AUTO_ANNUAL_MILEAGE", new NumberValue(15000m)).ShouldSucceed();
        policy.Answer(line, "Q_AUTO_COMMUTE_KM", new NumberValue(20m)).ShouldSucceed();
        policy.Answer(line, "Q_AUTO_PRIOR_LOSSES", new NumberValue(0m)).ShouldSucceed();
        policy.Answer(line, "Q_AUTO_BUSINESS_USE", new BooleanValue(false)).ShouldSucceed();
        return policy;
    }

    /// <summary>
    /// An auto quote with the answers the bind status requires and no referral, decline or uncovered
    /// requirement: the draft <see cref="Policy.Bind"/> accepts.
    /// </summary>
    internal static Policy BindableQuote(LineDefinition line)
    {
        Policy policy = AutoQuote(line);
        policy.Answer(line, "Q_AUTO_OWNERSHIP", new TextValue("OWNED")).ShouldSucceed();
        policy.Answer(line, "Q_AUTO_PRIMARY_DRIVER", new PartyReferenceValue(NamedInsuredId)).ShouldSucceed();
        return policy;
    }

    /// <summary>A bound auto policy.</summary>
    internal static Policy Bound(LineDefinition line)
    {
        Policy policy = BindableQuote(line);
        policy.Bind(line, PolicyNumberFormat.PolicyNumber(line.Code, BindMoment.Year, 417), BindMoment).ShouldSucceed();
        return policy;
    }

    /// <summary>A homeowners quote with the base deductible of A and B and the derived limit of B resolved.</summary>
    internal static Policy PropertyQuote(LineDefinition line)
    {
        Policy policy = Create(line, EffectiveDate, ExpirationDate);
        policy.SetForm(PolicyForm.Ho3, Later).ShouldSucceed();
        policy.SetParty(Individual(NamedInsuredId, PartyRoles.NamedInsured), Later).ShouldSucceed();

        Address address = new("LV", "Riga", "Brivibas iela 12", "LV-1010");
        policy.SetObject(
            new PropertyLocation
            {
                ObjectId = DwellingId,
                SumInsured = 180000m,
                ConstructionType = ConstructionType.Masonry,
                YearBuilt = 2004,
                ProtectionClass = 5,
                Occupancy = Occupancy.Owner,
                Usage = PropertyUsage.Primary,
                ReplacementCost = 180000m,
                Address = address,
            },
            Later).ShouldSucceed();

        policy.SetCoverage(
            new Coverage
            {
                CoverageId = DwellingCoverageId,
                Code = "PROP_A",
                NameSnapshot = "Dwelling",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                ObjectId = DwellingId,
                Limits = [new Limit(LimitScope.SumInsured, 0m)],
                Deductibles = [new Deductible(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE")],
            },
            Later).ShouldSucceed();

        policy.SetCoverage(
            new Coverage
            {
                CoverageId = OtherStructuresId,
                Code = "PROP_B",
                NameSnapshot = "Other structures",
                Category = CoverageCategory.Property,
                Scope = CoverageScope.PerObject,
                ObjectId = DwellingId,
                Limits = [new Limit(LimitScope.SumInsured, 0m, new DerivedFrom("PROP_A", 10m))],
                Deductibles = [new Deductible(DeductibleType.Fixed, 300m, DeductibleBasis.PerClaim, "BASE_DEDUCTIBLE")],
            },
            Later).ShouldSucceed();

        policy.SetCoverage(
            new Coverage
            {
                CoverageId = PersonalLiabilityId,
                Code = "PROP_E",
                NameSnapshot = "Personal liability",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerPolicy,
                Limits = [new Limit(LimitScope.PerOccurrence, 300000m)],
            },
            Later).ShouldSucceed();

        policy.ResolveLimits();
        return policy;
    }

    /// <summary>A travel quote whose cover contains the trip and whose questions are all answered.</summary>
    internal static Policy TravelQuote(LineDefinition line)
    {
        DateOnly start = new(2027, 3, 1);
        DateOnly end = new(2027, 3, 11);
        Policy policy = Create(line, start, end);
        policy.SetParty(Individual(NamedInsuredId, PartyRoles.NamedInsured), Later).ShouldSucceed();
        policy.SetObject(
            new Trip
            {
                ObjectId = TripId,
                DestinationCountries = ["ES"],
                StartDate = start,
                EndDate = end,
                TripCost = 2600m,
                TripType = TripType.OneTrip,
                Purpose = TripPurpose.Tourism,
                TravellerPartyIds = [NamedInsuredId],
            },
            Later).ShouldSucceed();

        policy.SetCoverage(TravelCoverage(line, TravelMedicalId, "TRV_MED", "MED_100", 100000m), Later).ShouldSucceed();
        policy.SetCoverage(TravelCoverage(line, TravelEvacuationId, "TRV_EVAC", "EVAC_500", 500000m), Later).ShouldSucceed();

        policy.Answer(line, "Q_TRV_RESIDENCY", new TextValue("LV")).ShouldSucceed();
        policy.Answer(line, "Q_TRV_DESTINATION", new TextListValue(["ES"])).ShouldSucceed();
        policy.Answer(line, "Q_TRV_DATES", new DateRangeValue(start, end)).ShouldSucceed();
        policy.Answer(line, "Q_TRV_TRAVELLERS", new PartyListValue([NamedInsuredId])).ShouldSucceed();
        return policy;
    }

    /// <summary>A quote of the line, with the identity the domain requires and nothing else.</summary>
    internal static Policy Create(LineDefinition line, DateOnly effectiveDate, DateOnly expirationDate) =>
        Policy.Create(
            PolicyId,
            line.Code,
            line.CatalogVersion,
            PolicyNumberFormat.QuoteNumber(line.Code, QuoteDate.Year, 417),
            QuoteDate,
            effectiveDate,
            expirationDate,
            "LV",
            line.Currency,
            Created).ShouldSucceed();

    internal static Address Address() => new("LV", "Riga", "Brivibas iela 12", "LV-1010");

    internal static Party Individual(Guid partyId, PartyRoles roles, string? name = null) => new()
    {
        PartyId = partyId,
        Type = PartyType.Individual,
        Roles = roles,
        FullName = name ?? "Anna Berzina",
        Identifier = "PC-000000001",
        DateOfBirth = new DateOnly(1992, 3, 14),
        Address = Address(),
        LicenseNumber = "LV-0000001",
        LicenseCountry = "LV",
        LicenseSince = new DateOnly(2014, 6, 1),
    };

    internal static Vehicle Vehicle(Guid objectId, string vin = "JTDBR32E720123456") => new()
    {
        ObjectId = objectId,
        SumInsured = 25000m,
        Vin = vin,
        Make = "Toyota",
        Model = "Corolla",
        Year = 2021,
        Usage = VehicleUsage.Commute,
        CostNew = 28000m,
        AntiTheft = true,
    };

    internal static Coverage BodilyInjury(LineDefinition line) => Cover(
        line,
        BodilyInjuryId,
        "AUTO_LIAB_BI",
        [new Limit(LimitScope.PerPerson, 300000m), new Limit(LimitScope.PerAccident, 600000m)]);

    internal static Coverage PropertyDamage(LineDefinition line) => Cover(
        line,
        PropertyDamageId,
        "AUTO_LIAB_PD",
        [new Limit(LimitScope.PerAccident, 100000m)]);

    internal static Coverage Collision(LineDefinition line) => Cover(
        line,
        CollisionId,
        "AUTO_COLL",
        [new Limit(LimitScope.SumInsured, 0m)]);

    internal static Coverage Cover(
        LineDefinition line,
        Guid coverageId,
        string code,
        IReadOnlyList<Limit> limits,
        Guid? objectId = null)
    {
        CoverageDefinition definition = line.FindCoverage(code)
            ?? throw new InvalidOperationException($"The test line does not offer {code}.");

        return new Coverage
        {
            CoverageId = coverageId,
            Code = definition.Code,
            NameSnapshot = definition.Label,
            Category = definition.Category,
            Scope = definition.Scope,
            ObjectId = definition.Scope == CoverageScope.PerObject ? objectId ?? VehicleId : null,
            Limits = limits,
        };
    }

    private static Coverage TravelCoverage(
        LineDefinition line,
        Guid coverageId,
        string code,
        string limitSetKey,
        decimal amount)
    {
        CoverageDefinition definition = line.FindCoverage(code)
            ?? throw new InvalidOperationException($"The test line does not offer {code}.");
        LimitSet limitSet = definition.FindLimitSet(limitSetKey)
            ?? throw new InvalidOperationException($"The test line does not publish the limit set {limitSetKey}.");

        return new Coverage
        {
            CoverageId = coverageId,
            Code = definition.Code,
            NameSnapshot = definition.Label,
            Category = definition.Category,
            Scope = definition.Scope,
            ObjectId = TripId,
            Limits = [.. limitSet.Limits.Select(entry => new Limit(entry.Scope, amount))],
        };
    }
}
