using System.Globalization;
using System.Text.Json.Nodes;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// Builds the canonical document of a policy from the draft and the snapshot that priced it
/// (docs/policy-document.md §2, §5).
/// </summary>
/// <remarks>
/// <para>
/// The builder is deterministic: the same draft and the same snapshot produce a byte-identical document,
/// because the parties, the objects, the coverages and the answers are read in the order the draft holds
/// them and the premium rows in the order of the catalog. Nothing is read from the clock — the moments are
/// the ones the draft records — so an export is a function of what the reader sees.
/// </para>
/// <para>
/// The premium block is the snapshot itself, never a number of the builder's own: the document shows what
/// the engine priced, which is the rule that keeps a stale total out of an exported policy
/// (ARCHITECTURE.md §4.9).
/// </para>
/// </remarks>
public static class PolicyDocumentBuilder
{
    /// <summary>The version of the document format this builder writes.</summary>
    public const string SchemaVersion = "1.0";

    /// <summary>Builds the document of the draft.</summary>
    /// <param name="draft">The draft, with at least one party, one object and one coverage.</param>
    /// <param name="line">The catalog version of the draft, for the form's cause of loss.</param>
    /// <param name="snapshot">The premium the draft was priced at.</param>
    /// <param name="report">The validation of the draft, whose referrals the document publishes.</param>
    /// <returns>The document.</returns>
    /// <exception cref="ArgumentNullException">An input is null.</exception>
    public static PolicyDocument Build(
        Policy draft,
        LineDefinition line,
        PremiumSnapshot snapshot,
        PolicyValidationReport? report = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(snapshot);

        return new PolicyDocument
        {
            SchemaVersion = SchemaVersion,
            Policy = Header(draft, report),
            Parties = [.. draft.Parties.Select(Party)],
            Objects = [.. draft.Objects.Select(InsuredObject)],
            Coverages = [.. draft.Coverages.Select(coverage => Coverage(coverage, draft, line))],
            Underwriting = new PolicyDocumentUnderwriting
            {
                Answers = [.. draft.Answers.Select(Answer)],
            },
            Premium = Premium(snapshot),
            Audit = new PolicyDocumentAudit
            {
                CreatedAt = draft.CreatedAt,
                UpdatedAt = draft.UpdatedAt,
            },
        };
    }

    /// <summary>The identity, lifecycle and term block.</summary>
    private static PolicyDocumentHeader Header(Policy draft, PolicyValidationReport? report) => new()
    {
        PolicyId = draft.PolicyId,
        QuoteNumber = draft.QuoteNumber,
        PolicyNumber = draft.PolicyNumber,
        Status = StatusKey(draft.Status),
        LobCode = draft.LobCode,
        CatalogVersion = draft.CatalogVersion,
        PlanCode = draft.PlanCode,
        PolicyFormCode = draft.Form is { } form ? FormKey(form) : null,
        JurisdictionCode = draft.JurisdictionCode,
        Currency = draft.Currency,
        EffectiveDate = draft.EffectiveDate,
        ExpirationDate = draft.ExpirationDate,
        QuoteDate = draft.QuoteDate,
        BoundAt = draft.BoundAt,
        IssuedAt = draft.IssuedAt,
        ReferralReasons = report is null ? [] : [.. report.Referrals.Select(issue => issue.Code.Value)],
    };

    /// <summary>The party in the roles it holds.</summary>
    private static PolicyDocumentParty Party(Domain.Policies.Party party) => new()
    {
        PartyId = party.PartyId,
        PartyType = party.Type == PartyType.Organization ? "ORGANIZATION" : "INDIVIDUAL",
        Roles = RoleKeys(party.Roles),
        FullName = party.FullName,
        LegalName = party.LegalName,
        Identifier = party.Identifier,
        DateOfBirth = party.DateOfBirth,
        Email = party.Email,
        Phone = party.Phone,
        Address = party.Address is { } address ? Address(address) : null,
        LicenseNumber = party.LicenseNumber,
        LicenseCountry = party.LicenseCountry,
        LicenseSince = party.LicenseSince,
        VatNumber = party.VatNumber,
    };

    /// <summary>The address of a party or of a location.</summary>
    private static PolicyDocumentAddress Address(Domain.Policies.Address address) => new()
    {
        Country = address.Country,
        City = address.City,
        Street = address.Street,
        PostalCode = address.PostalCode,
    };

    /// <summary>The subject of insurance, with the details of its kind.</summary>
    private static PolicyDocumentObject InsuredObject(InsuredObject insuredObject) => new()
    {
        ObjectId = insuredObject.ObjectId,
        ObjectType = ObjectTypeKey(insuredObject.ObjectType),
        ExternalRef = insuredObject.ExternalRef,
        SumInsured = insuredObject.SumInsured,
        Details = insuredObject switch
        {
            Vehicle vehicle => VehicleDetails(vehicle),
            PropertyLocation location => PropertyDetails(location),
            Trip trip => TripDetails(trip),
            _ => throw new ArgumentOutOfRangeException(
                nameof(insuredObject),
                insuredObject.GetType().Name,
                "The document has no branch for this kind of object."),
        },
    };

    /// <summary>The details of a vehicle.</summary>
    private static JsonObject VehicleDetails(Vehicle vehicle)
    {
        JsonObject details = [];
        Add(details, "vin", vehicle.Vin);
        Add(details, "make", vehicle.Make);
        Add(details, "model", vehicle.Model);
        Add(details, "year", vehicle.Year);
        Add(details, "bodyType", vehicle.BodyType);
        Add(details, "fuel", vehicle.Fuel is { } fuel ? FuelKey(fuel) : null);
        Add(details, "enginePowerKw", vehicle.EnginePowerKw);
        Add(details, "costNew", vehicle.CostNew);
        Add(details, "marketValue", vehicle.MarketValue);
        Add(details, "purchaseDate", vehicle.PurchaseDate);
        Add(details, "plate", vehicle.Plate);
        Add(details, "usage", vehicle.Usage is { } usage ? UsageKey(usage) : null);
        Add(details, "annualMileage", vehicle.AnnualMileage);
        Add(details, "garagingTerritory", vehicle.GaragingTerritory);
        Add(details, "safetyDevices", vehicle.SafetyDevices is { } safety ? SafetyKey(safety) : null);
        Add(details, "antiTheft", vehicle.AntiTheft);
        Add(details, "isLeasedOrFinanced", vehicle.IsLeasedOrFinanced);
        return details;
    }

    /// <summary>The details of a dwelling.</summary>
    private static JsonObject PropertyDetails(PropertyLocation location)
    {
        JsonObject details = [];
        Add(details, "constructionType", location.ConstructionType is { } construction ? ConstructionKey(construction) : null);
        Add(details, "yearBuilt", location.YearBuilt);
        Add(details, "protectionClass", location.ProtectionClass);
        Add(details, "occupancy", location.Occupancy is { } occupancy ? OccupancyKey(occupancy) : null);
        Add(details, "usage", location.Usage is { } usage ? PropertyUsageKey(usage) : null);
        Add(details, "replacementCost", location.ReplacementCost);
        Add(details, "contentsValue", location.ContentsValue);
        Add(details, "roofType", location.RoofType);
        Add(details, "roofAge", location.RoofAge);
        Add(details, "livingAreaSqm", location.LivingAreaSqm);
        Add(details, "security", location.Security is { } security ? AlarmKey(security) : null);
        Add(details, "leakProtection", location.LeakProtection);
        Add(details, "hasPool", location.HasPool);
        Add(details, "hasFuelTank", location.HasFuelTank);
        Add(details, "floodZone", location.FloodZone is { } floodZone ? FloodZoneKey(floodZone) : null);
        Add(details, "insuranceToValuePercent", location.InsuranceToValuePercent);
        Add(details, "address", location.Address is { } address ? Writer(Address(address)) : null);
        return details;
    }

    /// <summary>The details of a trip.</summary>
    private static JsonObject TripDetails(Trip trip)
    {
        JsonObject details = [];
        Add(details, "destinationCountries", trip.DestinationCountries.Count == 0 ? null : List(trip.DestinationCountries));
        Add(details, "startDate", trip.StartDate);
        Add(details, "endDate", trip.EndDate);
        Add(details, "tripCost", trip.TripCost);
        Add(details, "tripType", trip.TripType is { } tripType ? TripTypeKey(tripType) : null);
        Add(details, "purpose", trip.Purpose is { } purpose ? PurposeKey(purpose) : null);
        Add(details, "hasCruise", trip.HasCruise);
        Add(details, "activities", trip.Activities is { } activities ? ActivityKey(activities) : null);
        Add(details, "travellerPartyIds", trip.TravellerPartyIds.Count == 0 ? null : List(trip.TravellerPartyIds));
        return details;
    }

    /// <summary>A coverage with its limits, its deductibles and the cause of loss of a property form.</summary>
    private static PolicyDocumentCoverage Coverage(Coverage coverage, Policy draft, LineDefinition line) => new()
    {
        CoverageId = coverage.CoverageId,
        CoverageCode = coverage.Code,
        NameSnapshot = coverage.NameSnapshot,
        Category = CategoryKey(coverage.Category),
        AppliesTo = coverage.Scope == CoverageScope.PerPolicy ? "POLICY" : "OBJECT",
        ObjectId = coverage.ObjectId,
        Status = coverage.Status == CoverageStatus.Removed ? "REMOVED" : "ACTIVE",
        SelectedAt = coverage.SelectedAt,
        PerilBasis = PerilBasis(coverage, draft, line),
        Limits = [.. coverage.Limits.Select(limit => new PolicyDocumentLimit
        {
            Scope = LimitScopeKey(limit.Scope),
            Amount = limit.Amount,
            DerivedFrom = limit.DerivedFrom is { } derivation
                ? new PolicyDocumentDerivation
                {
                    CoverageCode = derivation.CoverageCode,
                    Percent = derivation.Percent,
                }
                : null,
        })],
        Deductibles = [.. coverage.Deductibles.Select(deductible => new PolicyDocumentDeductible
        {
            Type = DeductibleTypeKey(deductible.Type),
            Amount = deductible.Amount,
            Basis = deductible.Basis == DeductibleBasis.PerEvent ? "PER_EVENT" : "PER_CLAIM",
            Group = deductible.Group,
        })],
    };

    /// <summary>The cause of loss of a property coverage: named perils under HO-2, all risk under HO-3 and HO-5.</summary>
    private static string? PerilBasis(Coverage coverage, Policy draft, LineDefinition line)
    {
        if (line.SubjectType != InsuredObjectType.PropertyLocation
            || coverage.Category is not (CoverageCategory.Property or CoverageCategory.Liability))
        {
            return null;
        }

        return draft.Form == PolicyForm.Ho2 ? "NAMED_PERILS" : "ALL_RISK";
    }

    /// <summary>An answer, in the JSON type its question requires.</summary>
    private static PolicyDocumentAnswer Answer(UnderwritingAnswer answer) => new()
    {
        QuestionCode = answer.QuestionCode,
        QuestionVersion = answer.QuestionVersion,
        ObjectId = answer.ObjectId,
        PartyId = answer.PartyId,
        Value = Value(answer.Value),
        AnsweredAt = answer.AnsweredAt ?? default,
    };

    /// <summary>The value of an answer as a JSON node.</summary>
    private static JsonNode Value(UnderwritingValue value) => value switch
    {
        BooleanValue boolean => JsonValue.Create(boolean.Value),
        NumberValue number => JsonValue.Create(number.Value),
        TextValue text => JsonValue.Create(text.Value),
        DateValue date => JsonValue.Create(date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        DateRangeValue range => new JsonObject
        {
            ["from"] = range.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["to"] = range.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        },
        PartyReferenceValue reference => JsonValue.Create(reference.PartyId.ToString("D", CultureInfo.InvariantCulture)),
        PartyListValue list => List(list.PartyIds),
        TextListValue values => List(values.Values),
        _ => throw new ArgumentOutOfRangeException(
            nameof(value),
            value.GetType().Name,
            "The document has no branch for this kind of answer."),
    };

    /// <summary>The premium snapshot as the document records it.</summary>
    private static PolicyDocumentPremium Premium(PremiumSnapshot snapshot) => new()
    {
        SnapshotId = snapshot.SnapshotId,
        EngineVersion = snapshot.EngineVersion,
        Rows = [.. snapshot.Rows.Select(row => new PolicyDocumentPremiumRow
        {
            CoverageCode = row.CoverageCode,
            ObjectId = row.ObjectId,
            RateType = RateTypeKey(row.RateType),
            RateValue = row.RateValue,
            ExposureUnits = row.ExposureUnits,
            Base = row.Base,
            FactorsApplied = [.. row.FactorsApplied.Select(factor => new PolicyDocumentAppliedFactor
            {
                Code = factor.Code,
                BandKey = factor.BandKey,
                Multiplier = factor.Multiplier,
            })],
            LimitMultiplier = row.LimitMultiplier,
            DeductibleMultiplier = row.DeductibleMultiplier,
            Premium = row.Premium,
        })],
        Adjustments = [.. snapshot.Adjustments.Select(adjustment => new PolicyDocumentAdjustment
        {
            Code = adjustment.Code,
            Label = adjustment.Label,
            Kind = adjustment.Kind == AdjustmentKind.Minimum ? "MINIMUM" : "FEE",
            Amount = adjustment.Amount,
        })],
        Net = snapshot.Net,
        Fees = snapshot.Fees,
        TaxRate = snapshot.TaxRate,
        Tax = snapshot.Tax,
        Total = snapshot.Total,
        MinimumPremiumApplied = snapshot.MinimumPremiumApplied,
    };

    /// <summary>The roles of a party as the document names them, in the order the flag declares them.</summary>
    private static List<string> RoleKeys(PartyRoles roles)
    {
        List<string> keys = [];
        AddRole(keys, roles, PartyRoles.NamedInsured, "NAMED_INSURED");
        AddRole(keys, roles, PartyRoles.JointInsured, "JOINT_INSURED");
        AddRole(keys, roles, PartyRoles.Driver, "DRIVER");
        AddRole(keys, roles, PartyRoles.AdditionalInsured, "ADDITIONAL_INSURED");
        AddRole(keys, roles, PartyRoles.MortgageeLossPayee, "MORTGAGEE_LOSS_PAYEE");
        AddRole(keys, roles, PartyRoles.Beneficiary, "BENEFICIARY");
        AddRole(keys, roles, PartyRoles.Agent, "AGENT");
        return keys;
    }

    /// <summary>Adds a role when the party holds it.</summary>
    private static void AddRole(List<string> keys, PartyRoles roles, PartyRoles role, string key)
    {
        if (roles.HasFlag(role))
        {
            keys.Add(key);
        }
    }

    /// <summary>Adds a detail to the object, and nothing when the value is absent.</summary>
    private static void Add(JsonObject details, string name, string? value)
    {
        if (value is not null)
        {
            details[name] = value;
        }
    }

    /// <summary>Adds an integer detail to the object.</summary>
    private static void Add(JsonObject details, string name, int? value)
    {
        if (value is { } number)
        {
            details[name] = number;
        }
    }

    /// <summary>Adds a money detail to the object.</summary>
    private static void Add(JsonObject details, string name, decimal? value)
    {
        if (value is { } number)
        {
            details[name] = number;
        }
    }

    /// <summary>Adds a boolean detail to the object.</summary>
    private static void Add(JsonObject details, string name, bool? value)
    {
        if (value is { } flag)
        {
            details[name] = flag;
        }
    }

    /// <summary>Adds a day detail to the object.</summary>
    private static void Add(JsonObject details, string name, DateOnly? value)
    {
        if (value is { } day)
        {
            details[name] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Adds a nested object to the object.</summary>
    private static void Add(JsonObject details, string name, JsonNode? value)
    {
        if (value is not null)
        {
            details[name] = value;
        }
    }

    /// <summary>A JSON array of codes.</summary>
    private static JsonArray List(IEnumerable<string> values)
    {
        JsonArray array = [];
        foreach (string value in values)
        {
            array.Add(value);
        }

        return array;
    }

    /// <summary>A JSON array of identities.</summary>
    private static JsonArray List(IEnumerable<Guid> values)
    {
        JsonArray array = [];
        foreach (Guid value in values)
        {
            array.Add(value.ToString("D", CultureInfo.InvariantCulture));
        }

        return array;
    }

    /// <summary>A built value as a node, for a detail that is itself an object.</summary>
    private static JsonObject Writer(PolicyDocumentAddress address) => new()
    {
        ["country"] = address.Country,
        ["city"] = address.City,
        ["street"] = address.Street,
        ["postalCode"] = address.PostalCode,
    };

    private static string StatusKey(PolicyStatus status) => status switch
    {
        PolicyStatus.Quote => "QUOTE",
        PolicyStatus.Bound => "BOUND",
        _ => "ISSUED",
    };

    private static string FormKey(PolicyForm form) => form switch
    {
        PolicyForm.Ho2 => "HO-2",
        PolicyForm.Ho3 => "HO-3",
        _ => "HO-5",
    };

    private static string ObjectTypeKey(InsuredObjectType objectType) => objectType switch
    {
        InsuredObjectType.Vehicle => "VEHICLE",
        InsuredObjectType.PropertyLocation => "PROPERTY_LOCATION",
        _ => "TRIP",
    };

    private static string CategoryKey(CoverageCategory category) => category switch
    {
        CoverageCategory.Liability => "LIABILITY",
        CoverageCategory.Property => "PROPERTY",
        CoverageCategory.Medical => "MEDICAL",
        CoverageCategory.Financial => "FINANCIAL",
        _ => "ASSISTANCE",
    };

    private static string LimitScopeKey(LimitScope scope) => scope switch
    {
        LimitScope.PerPerson => "PER_PERSON",
        LimitScope.PerAccident => "PER_ACCIDENT",
        LimitScope.PerOccurrence => "PER_OCCURRENCE",
        LimitScope.Aggregate => "AGGREGATE",
        LimitScope.PerDay => "PER_DAY",
        LimitScope.PerItem => "PER_ITEM",
        _ => "SUM_INSURED",
    };

    private static string DeductibleTypeKey(DeductibleType type) => type switch
    {
        DeductibleType.Percent => "PERCENT",
        DeductibleType.WaitingDays => "WAITING_DAYS",
        _ => "FIXED",
    };

    private static string RateTypeKey(RateType rateType) => rateType switch
    {
        RateType.PerMille => "PER_MILLE",
        RateType.PercentOfExposure => "PERCENT_OF_EXPOSURE",
        _ => "FLAT",
    };

    private static string FuelKey(FuelType fuel) => fuel switch
    {
        FuelType.Diesel => "DIESEL",
        FuelType.Hybrid => "HYBRID",
        FuelType.Electric => "ELECTRIC",
        FuelType.Lpg => "LPG",
        FuelType.Other => "OTHER",
        _ => "PETROL",
    };

    private static string UsageKey(VehicleUsage usage) => usage switch
    {
        VehicleUsage.Commute => "COMMUTE",
        VehicleUsage.Business => "BUSINESS",
        VehicleUsage.Farm => "FARM",
        _ => "PLEASURE",
    };

    private static string SafetyKey(SafetyDevices devices) => devices switch
    {
        SafetyDevices.Full => "SAFE_FULL",
        SafetyDevices.Partial => "SAFE_PART",
        _ => "SAFE_NONE",
    };

    private static string ConstructionKey(ConstructionType construction) => construction switch
    {
        ConstructionType.Mixed => "MIXED",
        ConstructionType.Frame => "FRAME",
        _ => "MASONRY",
    };

    private static string OccupancyKey(Occupancy occupancy) =>
        occupancy == Occupancy.Tenant ? "TENANT" : "OWNER";

    private static string PropertyUsageKey(PropertyUsage usage) => usage switch
    {
        PropertyUsage.Secondary => "SECONDARY",
        PropertyUsage.Seasonal => "SEASONAL",
        _ => "PRIMARY",
    };

    private static string AlarmKey(AlarmType alarm) => alarm switch
    {
        AlarmType.Local => "ALARM_LOCAL",
        AlarmType.Monitored => "ALARM_MONITORED",
        _ => "ALARM_NONE",
    };

    private static string FloodZoneKey(FloodZone zone) => zone switch
    {
        FloodZone.Yes => "YES",
        FloodZone.Unknown => "UNKNOWN",
        _ => "NO",
    };

    private static string TripTypeKey(TripType tripType) =>
        tripType == TripType.Annual ? "ANNUAL" : "SINGLE";

    private static string PurposeKey(TripPurpose purpose) => purpose switch
    {
        TripPurpose.Business => "BUSINESS",
        TripPurpose.Study => "STUDY",
        TripPurpose.Work => "WORK",
        TripPurpose.Migration => "MIGRATION",
        _ => "TOURISM",
    };

    private static string ActivityKey(SportLevel level) => level switch
    {
        SportLevel.Active => "SPORT_YES",
        SportLevel.Extreme => "SPORT_EXTREME",
        _ => "SPORT_NO",
    };
}
