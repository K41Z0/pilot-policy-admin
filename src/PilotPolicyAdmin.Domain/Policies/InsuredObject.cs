namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>The kind of subject a policy insures (docs/policy-schema-v1.json, objectType).</summary>
public enum InsuredObjectType
{
    /// <summary>A motor vehicle.</summary>
    Vehicle = 0,

    /// <summary>A dwelling and its site.</summary>
    PropertyLocation = 1,

    /// <summary>A trip, with its travellers, dates and cost.</summary>
    Trip = 2,
}

/// <summary>Fuel a vehicle runs on.</summary>
public enum FuelType
{
    /// <summary>Petrol.</summary>
    Petrol = 0,

    /// <summary>Diesel.</summary>
    Diesel = 1,

    /// <summary>Hybrid, petrol or diesel with electric assistance.</summary>
    Hybrid = 2,

    /// <summary>Battery electric.</summary>
    Electric = 3,

    /// <summary>Liquefied petroleum gas.</summary>
    Lpg = 4,

    /// <summary>Anything else.</summary>
    Other = 5,
}

/// <summary>How a vehicle is used; the same vocabulary as the usage question.</summary>
public enum VehicleUsage
{
    /// <summary>Private use without driving to work.</summary>
    Pleasure = 0,

    /// <summary>Driving to work or to school.</summary>
    Commute = 1,

    /// <summary>Commercial use.</summary>
    Business = 2,

    /// <summary>Farm use.</summary>
    Farm = 3,
}

/// <summary>How much passive safety equipment a vehicle carries.</summary>
public enum SafetyDevices
{
    /// <summary>No passive safety equipment.</summary>
    None = 0,

    /// <summary>Some of it.</summary>
    Partial = 1,

    /// <summary>Airbags, ABS and ESP.</summary>
    Full = 2,
}

/// <summary>The material a dwelling is built of.</summary>
public enum ConstructionType
{
    /// <summary>Stone, brick or concrete.</summary>
    Masonry = 0,

    /// <summary>A mixture of masonry and frame.</summary>
    Mixed = 1,

    /// <summary>Timber frame.</summary>
    Frame = 2,
}

/// <summary>Whether the insured lives in the dwelling.</summary>
public enum Occupancy
{
    /// <summary>The owner lives there.</summary>
    Owner = 0,

    /// <summary>The insured is a tenant.</summary>
    Tenant = 1,
}

/// <summary>How a dwelling is used.</summary>
public enum PropertyUsage
{
    /// <summary>The main home.</summary>
    Primary = 0,

    /// <summary>A second home.</summary>
    Secondary = 1,

    /// <summary>A seasonal home.</summary>
    Seasonal = 2,
}

/// <summary>The burglar alarm of a dwelling.</summary>
public enum AlarmType
{
    /// <summary>No alarm.</summary>
    None = 0,

    /// <summary>A local siren.</summary>
    Local = 1,

    /// <summary>An alarm monitored by a response centre.</summary>
    Monitored = 2,
}

/// <summary>Whether the location is in a flood zone.</summary>
public enum FloodZone
{
    /// <summary>Not in a flood zone.</summary>
    No = 0,

    /// <summary>In a flood zone.</summary>
    Yes = 1,

    /// <summary>Not known.</summary>
    Unknown = 2,
}

/// <summary>Whether a trip is a single trip or an annual multi-trip cover.</summary>
public enum TripType
{
    /// <summary>One trip.</summary>
    OneTrip = 0,

    /// <summary>An annual cover of several trips.</summary>
    Annual = 1,
}

/// <summary>The purpose of a trip.</summary>
public enum TripPurpose
{
    /// <summary>Tourism.</summary>
    Tourism = 0,

    /// <summary>Business travel.</summary>
    Business = 1,

    /// <summary>Study.</summary>
    Study = 2,

    /// <summary>Work abroad.</summary>
    Work = 3,

    /// <summary>Migration.</summary>
    Migration = 4,
}

/// <summary>The sporting activity a trip includes.</summary>
public enum SportLevel
{
    /// <summary>No active sport.</summary>
    None = 0,

    /// <summary>Active holidays, winter sports included.</summary>
    Active = 1,

    /// <summary>Extreme sports.</summary>
    Extreme = 2,
}

/// <summary>
/// The subject of insurance of one policy (docs/policy-document.md §2, objects).
/// </summary>
/// <remarks>
/// A policy has one line and one kind of subject, and the line says which. The details of each kind live
/// in its own type rather than in an untyped bag of fields, so a rule reads a named property and a
/// misspelt one is a build error.
/// </remarks>
public abstract record InsuredObject
{
    /// <summary>The stable identity of the object inside the policy.</summary>
    public required Guid ObjectId { get; init; }

    /// <summary>The kind of subject; it decides which details the object carries.</summary>
    public abstract InsuredObjectType ObjectType { get; }

    /// <summary>External identifier of the subject: a VIN, a cadastral number, a booking reference.</summary>
    public string? ExternalRef { get; init; }

    /// <summary>The insured value of the object, where the line prices from it.</summary>
    public decimal? SumInsured { get; init; }
}

/// <summary>A vehicle and the details the personal auto line rates from (ACORD 90 concepts).</summary>
public sealed record Vehicle : InsuredObject
{
    /// <inheritdoc />
    public override InsuredObjectType ObjectType => InsuredObjectType.Vehicle;

    /// <summary>The vehicle identification number: 17 characters, without I, O and Q.</summary>
    public string? Vin { get; init; }

    /// <summary>Manufacturer.</summary>
    public string? Make { get; init; }

    /// <summary>Model.</summary>
    public string? Model { get; init; }

    /// <summary>Model year.</summary>
    public int? Year { get; init; }

    /// <summary>Body type, for example a sedan or an estate.</summary>
    public string? BodyType { get; init; }

    /// <summary>Fuel.</summary>
    public FuelType? Fuel { get; init; }

    /// <summary>Engine power in kilowatts.</summary>
    public int? EnginePowerKw { get; init; }

    /// <summary>The cost of the vehicle when new: the base of the vehicle-group factor.</summary>
    public decimal? CostNew { get; init; }

    /// <summary>The current market value of the vehicle.</summary>
    public decimal? MarketValue { get; init; }

    /// <summary>The date the vehicle was bought.</summary>
    public DateOnly? PurchaseDate { get; init; }

    /// <summary>The registration plate.</summary>
    public string? Plate { get; init; }

    /// <summary>How the vehicle is used.</summary>
    public VehicleUsage? Usage { get; init; }

    /// <summary>Kilometres driven in a year.</summary>
    public int? AnnualMileage { get; init; }

    /// <summary>The territory the vehicle is garaged in, as the catalog keys it.</summary>
    public string? GaragingTerritory { get; init; }

    /// <summary>Passive safety equipment.</summary>
    public SafetyDevices? SafetyDevices { get; init; }

    /// <summary>Whether a factory or certified anti-theft device is fitted.</summary>
    public bool AntiTheft { get; init; }

    /// <summary>
    /// Whether the vehicle is leased or financed. Such a vehicle needs comprehensive and collision cover
    /// and a mortgagee or loss payee on the policy (docs/policy-document.md §4).
    /// </summary>
    public bool IsLeasedOrFinanced { get; init; }
}

/// <summary>A dwelling and the details the homeowners line rates from (ACORD 80 concepts).</summary>
public sealed record PropertyLocation : InsuredObject
{
    /// <inheritdoc />
    public override InsuredObjectType ObjectType => InsuredObjectType.PropertyLocation;

    /// <summary>Construction material.</summary>
    public ConstructionType? ConstructionType { get; init; }

    /// <summary>The year the dwelling was built.</summary>
    public int? YearBuilt { get; init; }

    /// <summary>The fire protection class of the territory, 1 (best) to 10.</summary>
    public int? ProtectionClass { get; init; }

    /// <summary>Whether the insured owns and lives in the dwelling.</summary>
    public Occupancy? Occupancy { get; init; }

    /// <summary>How the dwelling is used.</summary>
    public PropertyUsage? Usage { get; init; }

    /// <summary>The cost of rebuilding the dwelling: the base of coverage A.</summary>
    public decimal? ReplacementCost { get; init; }

    /// <summary>The value of the movable property in the dwelling.</summary>
    public decimal? ContentsValue { get; init; }

    /// <summary>Roof material.</summary>
    public string? RoofType { get; init; }

    /// <summary>The age of the roof in years.</summary>
    public int? RoofAge { get; init; }

    /// <summary>Living area in square metres.</summary>
    public int? LivingAreaSqm { get; init; }

    /// <summary>Burglar alarm.</summary>
    public AlarmType? Security { get; init; }

    /// <summary>Whether leak sensors or an automatic water shut-off are installed.</summary>
    public bool? LeakProtection { get; init; }

    /// <summary>Whether the site has a swimming pool.</summary>
    public bool? HasPool { get; init; }

    /// <summary>Whether the site has a fuel tank or gas installation.</summary>
    public bool? HasFuelTank { get; init; }

    /// <summary>Whether the location is in a flood zone.</summary>
    public FloodZone? FloodZone { get; init; }

    /// <summary>The share of the replacement cost the dwelling is insured for, in percent.</summary>
    public decimal? InsuranceToValuePercent { get; init; }

    /// <summary>The address of the dwelling.</summary>
    public Address? Address { get; init; }
}

/// <summary>A trip and the details the travel line rates from.</summary>
public sealed record Trip : InsuredObject
{
    /// <inheritdoc />
    public override InsuredObjectType ObjectType => InsuredObjectType.Trip;

    /// <summary>The destination countries, as ISO 3166-1 alpha-2 codes.</summary>
    public IReadOnlyList<string> DestinationCountries { get; init; } = [];

    /// <summary>The first day of the trip.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>The last day of the trip.</summary>
    public DateOnly? EndDate { get; init; }

    /// <summary>The total cost of the trip: the rating basis of cancellation and interruption.</summary>
    public decimal? TripCost { get; init; }

    /// <summary>Whether the trip is single or annual.</summary>
    public TripType? TripType { get; init; }

    /// <summary>The purpose of the trip.</summary>
    public TripPurpose? Purpose { get; init; }

    /// <summary>Whether the trip includes a cruise.</summary>
    public bool HasCruise { get; init; }

    /// <summary>The sporting activity the trip includes.</summary>
    public SportLevel? Activities { get; init; }

    /// <summary>The travellers, as parties of the same policy.</summary>
    public IReadOnlyList<Guid> TravellerPartyIds { get; init; } = [];
}
