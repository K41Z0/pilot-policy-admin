using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The vocabulary of the policy document: the key each catalog or domain value is written as, and the
/// value a key names (docs/policy-schema-v1.json, docs/policy-document.md §2).
/// </summary>
/// <remarks>
/// <para>
/// One place for both directions, because the document is a round trip: the builder writes a key and the
/// reader must read back the value it named. A forward mapping alone would let the two drift, and the
/// drift would show as a document that imports as another document — the kind of defect that a schema
/// cannot see and a test only catches for the values it happens to use.
/// </para>
/// <para>
/// A reverse lookup answers <see langword="null"/> for a key it does not know. Untrusted input reaches
/// the reader (docs/policy-document.md §6), so an unknown key is refused there rather than thrown; a null
/// member of a document is then a detail the rules of the policy report, not a crash.
/// </para>
/// </remarks>
internal static class PolicyDocumentCodes
{
    /// <summary>The key of a lifecycle status of a phase-1 document.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The status is <see cref="PolicyStatus.Cancelled"/>, which no phase-1 document records: a cancelled
    /// policy is a registry policy and is written as a phase-2 file (docs/phase2-domain.md §11).
    /// </exception>
    internal static string Key(PolicyStatus status) => status switch
    {
        PolicyStatus.Quote => "QUOTE",
        PolicyStatus.Bound => "BOUND",
        PolicyStatus.Issued => "ISSUED",
        _ => throw new ArgumentOutOfRangeException(
            nameof(status),
            status,
            "A phase-1 document describes a quote, a bound policy or an issued policy."),
    };

    /// <summary>The status a key names, or <see langword="null"/>.</summary>
    internal static PolicyStatus? ParseStatus(string? value) => value switch
    {
        "QUOTE" => PolicyStatus.Quote,
        "BOUND" => PolicyStatus.Bound,
        "ISSUED" => PolicyStatus.Issued,
        _ => null,
    };

    /// <summary>The key of a policy form.</summary>
    internal static string Key(PolicyForm form) => form switch
    {
        PolicyForm.Ho2 => "HO-2",
        PolicyForm.Ho3 => "HO-3",
        _ => "HO-5",
    };

    /// <summary>The policy form a key names, or <see langword="null"/>.</summary>
    internal static PolicyForm? ParseForm(string? value) => value switch
    {
        "HO-2" => PolicyForm.Ho2,
        "HO-3" => PolicyForm.Ho3,
        "HO-5" => PolicyForm.Ho5,
        _ => null,
    };

    /// <summary>The key of a kind of subject.</summary>
    internal static string Key(InsuredObjectType objectType) => objectType switch
    {
        InsuredObjectType.Vehicle => "VEHICLE",
        InsuredObjectType.PropertyLocation => "PROPERTY_LOCATION",
        _ => "TRIP",
    };

    /// <summary>The kind of subject a key names, or <see langword="null"/>.</summary>
    internal static InsuredObjectType? ParseObjectType(string? value) => value switch
    {
        "VEHICLE" => InsuredObjectType.Vehicle,
        "PROPERTY_LOCATION" => InsuredObjectType.PropertyLocation,
        "TRIP" => InsuredObjectType.Trip,
        _ => null,
    };

    /// <summary>The key of the kind of party.</summary>
    internal static string Key(PartyType partyType) =>
        partyType == PartyType.Organization ? "ORGANIZATION" : "INDIVIDUAL";

    /// <summary>The kind of party a key names, or <see langword="null"/>.</summary>
    internal static PartyType? ParsePartyType(string? value) => value switch
    {
        "INDIVIDUAL" => PartyType.Individual,
        "ORGANIZATION" => PartyType.Organization,
        _ => null,
    };

    /// <summary>The keys of the roles a party holds, in the order the flags declare them.</summary>
    internal static IReadOnlyList<string> Keys(PartyRoles roles)
    {
        List<string> keys = [];
        Add(keys, roles, PartyRoles.NamedInsured, "NAMED_INSURED");
        Add(keys, roles, PartyRoles.JointInsured, "JOINT_INSURED");
        Add(keys, roles, PartyRoles.Driver, "DRIVER");
        Add(keys, roles, PartyRoles.AdditionalInsured, "ADDITIONAL_INSURED");
        Add(keys, roles, PartyRoles.MortgageeLossPayee, "MORTGAGEE_LOSS_PAYEE");
        Add(keys, roles, PartyRoles.Beneficiary, "BENEFICIARY");
        Add(keys, roles, PartyRoles.Agent, "AGENT");
        return keys;
    }

    /// <summary>The roles a list of keys names, or <see langword="null"/> when one of them is unknown.</summary>
    internal static PartyRoles? ParseRoles(IEnumerable<string> keys)
    {
        PartyRoles roles = PartyRoles.None;
        foreach (string key in keys)
        {
            PartyRoles? role = key switch
            {
                "NAMED_INSURED" => PartyRoles.NamedInsured,
                "JOINT_INSURED" => PartyRoles.JointInsured,
                "DRIVER" => PartyRoles.Driver,
                "ADDITIONAL_INSURED" => PartyRoles.AdditionalInsured,
                "MORTGAGEE_LOSS_PAYEE" => PartyRoles.MortgageeLossPayee,
                "BENEFICIARY" => PartyRoles.Beneficiary,
                "AGENT" => PartyRoles.Agent,
                _ => null,
            };

            if (role is not { } parsed)
            {
                return null;
            }

            roles |= parsed;
        }

        return roles;
    }

    /// <summary>The key of a coverage category.</summary>
    internal static string Key(CoverageCategory category) => category switch
    {
        CoverageCategory.Liability => "LIABILITY",
        CoverageCategory.Property => "PROPERTY",
        CoverageCategory.Medical => "MEDICAL",
        CoverageCategory.Financial => "FINANCIAL",
        _ => "ASSISTANCE",
    };

    /// <summary>The coverage category a key names, or <see langword="null"/>.</summary>
    internal static CoverageCategory? ParseCategory(string? value) => value switch
    {
        "LIABILITY" => CoverageCategory.Liability,
        "PROPERTY" => CoverageCategory.Property,
        "MEDICAL" => CoverageCategory.Medical,
        "FINANCIAL" => CoverageCategory.Financial,
        "ASSISTANCE" => CoverageCategory.Assistance,
        _ => null,
    };

    /// <summary>The key of the scope of a coverage.</summary>
    internal static string Key(CoverageScope scope) =>
        scope == CoverageScope.PerPolicy ? "POLICY" : "OBJECT";

    /// <summary>The scope a key names, or <see langword="null"/>.</summary>
    internal static CoverageScope? ParseScope(string? value) => value switch
    {
        "OBJECT" => CoverageScope.PerObject,
        "POLICY" => CoverageScope.PerPolicy,
        _ => null,
    };

    /// <summary>The key of the state of a coverage.</summary>
    internal static string Key(CoverageStatus status) =>
        status == CoverageStatus.Removed ? "REMOVED" : "ACTIVE";

    /// <summary>The state a key names, or <see langword="null"/>.</summary>
    internal static CoverageStatus? ParseCoverageStatus(string? value) => value switch
    {
        "ACTIVE" => CoverageStatus.Active,
        "REMOVED" => CoverageStatus.Removed,
        _ => null,
    };

    /// <summary>The key of the scope of a limit.</summary>
    internal static string Key(LimitScope scope) => scope switch
    {
        LimitScope.PerPerson => "PER_PERSON",
        LimitScope.PerAccident => "PER_ACCIDENT",
        LimitScope.PerOccurrence => "PER_OCCURRENCE",
        LimitScope.Aggregate => "AGGREGATE",
        LimitScope.PerDay => "PER_DAY",
        LimitScope.PerItem => "PER_ITEM",
        _ => "SUM_INSURED",
    };

    /// <summary>The scope of a limit a key names, or <see langword="null"/>.</summary>
    internal static LimitScope? ParseLimitScope(string? value) => value switch
    {
        "PER_PERSON" => LimitScope.PerPerson,
        "PER_ACCIDENT" => LimitScope.PerAccident,
        "PER_OCCURRENCE" => LimitScope.PerOccurrence,
        "AGGREGATE" => LimitScope.Aggregate,
        "PER_DAY" => LimitScope.PerDay,
        "PER_ITEM" => LimitScope.PerItem,
        "SUM_INSURED" => LimitScope.SumInsured,
        _ => null,
    };

    /// <summary>The key of the type of a deductible.</summary>
    internal static string Key(DeductibleType type) => type switch
    {
        DeductibleType.Percent => "PERCENT",
        DeductibleType.WaitingDays => "WAITING_DAYS",
        _ => "FIXED",
    };

    /// <summary>The type of a deductible a key names, or <see langword="null"/>.</summary>
    internal static DeductibleType? ParseDeductibleType(string? value) => value switch
    {
        "FIXED" => DeductibleType.Fixed,
        "PERCENT" => DeductibleType.Percent,
        "WAITING_DAYS" => DeductibleType.WaitingDays,
        _ => null,
    };

    /// <summary>The key of what a deductible is counted against.</summary>
    internal static string Key(DeductibleBasis basis) =>
        basis == DeductibleBasis.PerEvent ? "PER_EVENT" : "PER_CLAIM";

    /// <summary>The basis a key names, or <see langword="null"/>.</summary>
    internal static DeductibleBasis? ParseDeductibleBasis(string? value) => value switch
    {
        "PER_CLAIM" => DeductibleBasis.PerClaim,
        "PER_EVENT" => DeductibleBasis.PerEvent,
        _ => null,
    };

    /// <summary>The key of a fuel.</summary>
    internal static string Key(FuelType fuel) => fuel switch
    {
        FuelType.Diesel => "DIESEL",
        FuelType.Hybrid => "HYBRID",
        FuelType.Electric => "ELECTRIC",
        FuelType.Lpg => "LPG",
        FuelType.Other => "OTHER",
        _ => "PETROL",
    };

    /// <summary>The fuel a key names, or <see langword="null"/>.</summary>
    internal static FuelType? ParseFuel(string? value) => value switch
    {
        "PETROL" => FuelType.Petrol,
        "DIESEL" => FuelType.Diesel,
        "HYBRID" => FuelType.Hybrid,
        "ELECTRIC" => FuelType.Electric,
        "LPG" => FuelType.Lpg,
        "OTHER" => FuelType.Other,
        _ => null,
    };

    /// <summary>The key of a use of a vehicle.</summary>
    internal static string Key(VehicleUsage usage) => usage switch
    {
        VehicleUsage.Commute => "COMMUTE",
        VehicleUsage.Business => "BUSINESS",
        VehicleUsage.Farm => "FARM",
        _ => "PLEASURE",
    };

    /// <summary>The use of a vehicle a key names, or <see langword="null"/>.</summary>
    internal static VehicleUsage? ParseVehicleUsage(string? value) => value switch
    {
        "PLEASURE" => VehicleUsage.Pleasure,
        "COMMUTE" => VehicleUsage.Commute,
        "BUSINESS" => VehicleUsage.Business,
        "FARM" => VehicleUsage.Farm,
        _ => null,
    };

    /// <summary>The key of the passive safety devices of a vehicle.</summary>
    internal static string Key(SafetyDevices devices) => devices switch
    {
        SafetyDevices.Full => "SAFE_FULL",
        SafetyDevices.Partial => "SAFE_PART",
        _ => "SAFE_NONE",
    };

    /// <summary>The safety devices a key names, or <see langword="null"/>.</summary>
    internal static SafetyDevices? ParseSafetyDevices(string? value) => value switch
    {
        "SAFE_FULL" => SafetyDevices.Full,
        "SAFE_PART" => SafetyDevices.Partial,
        "SAFE_NONE" => SafetyDevices.None,
        _ => null,
    };

    /// <summary>The key of the construction of a dwelling.</summary>
    internal static string Key(ConstructionType construction) => construction switch
    {
        ConstructionType.Mixed => "MIXED",
        ConstructionType.Frame => "FRAME",
        _ => "MASONRY",
    };

    /// <summary>The construction a key names, or <see langword="null"/>.</summary>
    internal static ConstructionType? ParseConstructionType(string? value) => value switch
    {
        "MASONRY" => ConstructionType.Masonry,
        "MIXED" => ConstructionType.Mixed,
        "FRAME" => ConstructionType.Frame,
        _ => null,
    };

    /// <summary>The key of the occupancy of a dwelling.</summary>
    internal static string Key(Occupancy occupancy) =>
        occupancy == Occupancy.Tenant ? "TENANT" : "OWNER";

    /// <summary>The occupancy a key names, or <see langword="null"/>.</summary>
    internal static Occupancy? ParseOccupancy(string? value) => value switch
    {
        "OWNER" => Occupancy.Owner,
        "TENANT" => Occupancy.Tenant,
        _ => null,
    };

    /// <summary>The key of the use of a dwelling.</summary>
    internal static string Key(PropertyUsage usage) => usage switch
    {
        PropertyUsage.Secondary => "SECONDARY",
        PropertyUsage.Seasonal => "SEASONAL",
        _ => "PRIMARY",
    };

    /// <summary>The use of a dwelling a key names, or <see langword="null"/>.</summary>
    internal static PropertyUsage? ParsePropertyUsage(string? value) => value switch
    {
        "PRIMARY" => PropertyUsage.Primary,
        "SECONDARY" => PropertyUsage.Secondary,
        "SEASONAL" => PropertyUsage.Seasonal,
        _ => null,
    };

    /// <summary>The key of the burglar alarm of a dwelling.</summary>
    internal static string Key(AlarmType alarm) => alarm switch
    {
        AlarmType.Local => "ALARM_LOCAL",
        AlarmType.Monitored => "ALARM_MONITORED",
        _ => "ALARM_NONE",
    };

    /// <summary>The alarm a key names, or <see langword="null"/>.</summary>
    internal static AlarmType? ParseAlarm(string? value) => value switch
    {
        "ALARM_LOCAL" => AlarmType.Local,
        "ALARM_MONITORED" => AlarmType.Monitored,
        "ALARM_NONE" => AlarmType.None,
        _ => null,
    };

    /// <summary>The key of a flood zone.</summary>
    internal static string Key(FloodZone zone) => zone switch
    {
        FloodZone.Yes => "YES",
        FloodZone.Unknown => "UNKNOWN",
        _ => "NO",
    };

    /// <summary>The flood zone a key names, or <see langword="null"/>.</summary>
    internal static FloodZone? ParseFloodZone(string? value) => value switch
    {
        "NO" => FloodZone.No,
        "YES" => FloodZone.Yes,
        "UNKNOWN" => FloodZone.Unknown,
        _ => null,
    };

    /// <summary>The key of a kind of trip.</summary>
    internal static string Key(TripType tripType) =>
        tripType == TripType.Annual ? "ANNUAL" : "SINGLE";

    /// <summary>The kind of trip a key names, or <see langword="null"/>.</summary>
    internal static TripType? ParseTripType(string? value) => value switch
    {
        "SINGLE" => TripType.OneTrip,
        "ANNUAL" => TripType.Annual,
        _ => null,
    };

    /// <summary>The key of the purpose of a trip.</summary>
    internal static string Key(TripPurpose purpose) => purpose switch
    {
        TripPurpose.Business => "BUSINESS",
        TripPurpose.Study => "STUDY",
        TripPurpose.Work => "WORK",
        TripPurpose.Migration => "MIGRATION",
        _ => "TOURISM",
    };

    /// <summary>The purpose of a trip a key names, or <see langword="null"/>.</summary>
    internal static TripPurpose? ParseTripPurpose(string? value) => value switch
    {
        "TOURISM" => TripPurpose.Tourism,
        "BUSINESS" => TripPurpose.Business,
        "STUDY" => TripPurpose.Study,
        "WORK" => TripPurpose.Work,
        "MIGRATION" => TripPurpose.Migration,
        _ => null,
    };

    /// <summary>The key of the sport included in a trip.</summary>
    internal static string Key(SportLevel level) => level switch
    {
        SportLevel.Active => "SPORT_YES",
        SportLevel.Extreme => "SPORT_EXTREME",
        _ => "SPORT_NO",
    };

    /// <summary>The sport of a trip a key names, or <see langword="null"/>.</summary>
    internal static SportLevel? ParseSportLevel(string? value) => value switch
    {
        "SPORT_NO" => SportLevel.None,
        "SPORT_YES" => SportLevel.Active,
        "SPORT_EXTREME" => SportLevel.Extreme,
        _ => null,
    };

    /// <summary>The rate of a premium row, as the document writes it.</summary>
    internal static string Key(RateType rateType) => rateType switch
    {
        RateType.PerMille => "PER_MILLE",
        RateType.PercentOfExposure => "PERCENT_OF_EXPOSURE",
        _ => "FLAT",
    };

    /// <summary>The rate a key names, or <see langword="null"/>.</summary>
    internal static RateType? ParseRateType(string? value) => value switch
    {
        "FLAT" => RateType.Flat,
        "PER_MILLE" => RateType.PerMille,
        "PERCENT_OF_EXPOSURE" => RateType.PercentOfExposure,
        _ => null,
    };

    /// <summary>Adds the key of a role when the party holds it.</summary>
    private static void Add(List<string> keys, PartyRoles roles, PartyRoles role, string key)
    {
        if (roles.HasFlag(role))
        {
            keys.Add(key);
        }
    }
}
