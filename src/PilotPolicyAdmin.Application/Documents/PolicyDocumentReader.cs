using System.Globalization;
using System.Text.Json.Nodes;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// Reads a policy out of its document: the draft, its parts and its lifecycle position
/// (docs/policy-document.md §4, §6).
/// </summary>
/// <remarks>
/// <para>
/// The document is the persistence unit (ARCHITECTURE.md §9), so an import is not a copy of a file into a
/// model: it is the reconstruction of the draft that produced the file. The ids travel with the parts —
/// a re-export keeps them and the import never invents one — and the aggregate is filled through the same
/// operations a reader's edits use, so a document cannot bring a draft into a state the wizard could not
/// reach.
/// </para>
/// <para>
/// The moments are the ones the document records, never the clock: a quote replays its parts at
/// <c>audit.updatedAt</c>, a bound or issued document replays them at its bind moment and is then moved
/// through the transitions it records. A document is not a picture of a policy but the policy itself —
/// refusing one that cannot be replayed is the point, not a limitation.
/// </para>
/// </remarks>
internal static class PolicyDocumentReader
{
    /// <summary>Rebuilds the draft a document describes.</summary>
    /// <param name="document">The document, already parsed and shape-checked.</param>
    /// <param name="line">The catalog version the document names.</param>
    /// <returns>The draft, or the first reason the document does not describe one.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    internal static Result<Policy> Read(PolicyDocument document, LineDefinition line)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(line);

        PolicyDocumentHeader header = document.Policy;
        PolicyStatus? status = PolicyDocumentCodes.ParseStatus(header.Status);
        if (status is not { } parsedStatus)
        {
            return Invalid<Policy>($"The document has no usable status '{header.Status}'.");
        }

        if (parsedStatus != PolicyStatus.Quote
            && (header.PolicyNumber is null || header.BoundAt is not { }))
        {
            return Invalid<Policy>("A document past the quote records no policy number or no bind moment.");
        }

        // A bound or issued document is replayed at the moment of its bind: the aggregate refuses an edit
        // after the bind and a bind earlier than the last change, so the parts carry the moment the status
        // moved. A quote is replayed at its last change, which is what its audit records.
        DateTimeOffset at = parsedStatus == PolicyStatus.Quote
            ? document.Audit.UpdatedAt
            : header.BoundAt!.Value;
        if (at < document.Audit.CreatedAt)
        {
            return Invalid<Policy>("The last change of the document is older than its creation.");
        }

        Result<Policy> created = Policy.Create(
            header.PolicyId,
            header.LobCode,
            header.CatalogVersion,
            header.QuoteNumber,
            header.QuoteDate,
            header.EffectiveDate,
            header.ExpirationDate,
            header.JurisdictionCode,
            header.Currency,
            document.Audit.CreatedAt);
        if (created.IsFailure)
        {
            return created;
        }

        Policy policy = created.Value;

        Result<List<Party>> parties = Map(document.Parties, Party);
        if (parties.IsFailure)
        {
            return Result.Failure<Policy>(parties.Error!);
        }

        Result<List<InsuredObject>> objects = Map(document.Objects, InsuredObject);
        if (objects.IsFailure)
        {
            return Result.Failure<Policy>(objects.Error!);
        }

        Result<List<Coverage>> coverages = Map(document.Coverages, Coverage);
        if (coverages.IsFailure)
        {
            return Result.Failure<Policy>(coverages.Error!);
        }

        Result<List<UnderwritingAnswer>> answers = Map(
            document.Underwriting.Answers,
            answer => Answer(answer, line));
        if (answers.IsFailure)
        {
            return Result.Failure<Policy>(answers.Error!);
        }

        // The document is filled as a quote would be, with every moment of the file, and only then moved
        // to the status it records: the aggregate refuses an edit of a bound policy, which is the rule
        // that keeps a policy final.
        List<Func<Result>> steps = [];
        if (header.PlanCode is { } plan)
        {
            steps.Add(() => policy.SetPlan(plan, at));
        }

        if (header.PolicyFormCode is { } formCode)
        {
            PolicyForm? form = PolicyDocumentCodes.ParseForm(formCode);
            if (form is not { } parsedForm)
            {
                return Invalid<Policy>($"The document has no usable policyFormCode '{formCode}'.");
            }

            steps.Add(() => policy.SetForm(parsedForm, at));
        }

        steps.AddRange(parties.Value.Select(party => (Func<Result>)(() => policy.SetParty(party, at))));
        steps.AddRange(objects.Value.Select(insuredObject => (Func<Result>)(() => policy.SetObject(insuredObject, at))));
        steps.AddRange(coverages.Value.Select(coverage => (Func<Result>)(() => policy.SetCoverage(coverage, at))));
        steps.AddRange(answers.Value.Select(answer => (Func<Result>)(() => policy.SetAnswer(answer, at))));

        foreach (Func<Result> step in steps)
        {
            Result applied = step();
            if (applied.IsFailure)
            {
                return Result.Failure<Policy>(applied.Error!);
            }
        }

        return Status(policy, parsedStatus, header, line);
    }

    /// <summary>Moves the draft to the lifecycle position the document records.</summary>
    private static Result<Policy> Status(
        Policy policy,
        PolicyStatus status,
        PolicyDocumentHeader header,
        LineDefinition line)
    {
        if (status != PolicyStatus.Quote)
        {
            Result bound = policy.Bind(line, header.PolicyNumber!, header.BoundAt!.Value);
            if (bound.IsFailure)
            {
                return Result.Failure<Policy>(bound.Error!);
            }
        }

        if (status == PolicyStatus.Issued)
        {
            if (header.IssuedAt is not { } issuedAt)
            {
                return Invalid<Policy>("An issued document records no issue moment.");
            }

            Result issued = policy.Issue(issuedAt);
            if (issued.IsFailure)
            {
                return Result.Failure<Policy>(issued.Error!);
            }
        }

        return Result.Success(policy);
    }

    /// <summary>Maps a list of document values, stopping at the first one that cannot be read.</summary>
    private static Result<List<T>> Map<TSource, T>(IReadOnlyList<TSource> sources, Func<TSource, Result<T>> map)
    {
        List<T> values = [];
        foreach (TSource source in sources)
        {
            Result<T> mapped = map(source);
            if (mapped.IsFailure)
            {
                return Result.Failure<List<T>>(mapped.Error!);
            }

            values.Add(mapped.Value);
        }

        return Result.Success(values);
    }

    /// <summary>A party with the roles it holds.</summary>
    internal static Result<Party> Party(PolicyDocumentParty source)
    {
        PartyType? type = PolicyDocumentCodes.ParsePartyType(source.PartyType);
        if (type is not { } partyType)
        {
            return Invalid<Party>($"The document has no usable partyType '{source.PartyType}'.");
        }

        PartyRoles? roles = PolicyDocumentCodes.ParseRoles(source.Roles);
        if (roles is not { } parsedRoles)
        {
            return Invalid<Party>($"A role of party {source.PartyId} is not a role of the document.");
        }

        return Result.Success(new Party
        {
            PartyId = source.PartyId,
            Type = partyType,
            Roles = parsedRoles,
            FullName = source.FullName,
            LegalName = source.LegalName,
            Identifier = source.Identifier,
            DateOfBirth = source.DateOfBirth,
            Email = source.Email,
            Phone = source.Phone,
            Address = Address(source.Address),
            LicenseNumber = source.LicenseNumber,
            LicenseCountry = source.LicenseCountry,
            LicenseSince = source.LicenseSince,
            VatNumber = source.VatNumber,
        });
    }

    /// <summary>The subject of insurance with the details of its kind.</summary>
    internal static Result<InsuredObject> InsuredObject(PolicyDocumentObject source)
    {
        InsuredObjectType? type = PolicyDocumentCodes.ParseObjectType(source.ObjectType);
        if (type is not { } objectType)
        {
            return Invalid<InsuredObject>($"The document has no usable objectType '{source.ObjectType}'.");
        }

        JsonObject details = source.Details;
        return objectType switch
        {
            InsuredObjectType.Vehicle => Result.Success<InsuredObject>(new Vehicle
            {
                ObjectId = source.ObjectId,
                ExternalRef = source.ExternalRef,
                SumInsured = source.SumInsured,
                Vin = Text(details, "vin"),
                Make = Text(details, "make"),
                Model = Text(details, "model"),
                Year = Integer(details, "year"),
                BodyType = Text(details, "bodyType"),
                Fuel = PolicyDocumentCodes.ParseFuel(Text(details, "fuel")),
                EnginePowerKw = Integer(details, "enginePowerKw"),
                CostNew = Amount(details, "costNew"),
                MarketValue = Amount(details, "marketValue"),
                PurchaseDate = Day(details, "purchaseDate"),
                Plate = Text(details, "plate"),
                Usage = PolicyDocumentCodes.ParseVehicleUsage(Text(details, "usage")),
                AnnualMileage = Integer(details, "annualMileage"),
                GaragingTerritory = Text(details, "garagingTerritory"),
                SafetyDevices = PolicyDocumentCodes.ParseSafetyDevices(Text(details, "safetyDevices")),
                AntiTheft = Flag(details, "antiTheft") ?? false,
                IsLeasedOrFinanced = Flag(details, "isLeasedOrFinanced") ?? false,
            }),
            InsuredObjectType.PropertyLocation => Result.Success<InsuredObject>(new PropertyLocation
            {
                ObjectId = source.ObjectId,
                ExternalRef = source.ExternalRef,
                SumInsured = source.SumInsured,
                ConstructionType = PolicyDocumentCodes.ParseConstructionType(Text(details, "constructionType")),
                YearBuilt = Integer(details, "yearBuilt"),
                ProtectionClass = Integer(details, "protectionClass"),
                Occupancy = PolicyDocumentCodes.ParseOccupancy(Text(details, "occupancy")),
                Usage = PolicyDocumentCodes.ParsePropertyUsage(Text(details, "usage")),
                ReplacementCost = Amount(details, "replacementCost"),
                ContentsValue = Amount(details, "contentsValue"),
                RoofType = Text(details, "roofType"),
                RoofAge = Integer(details, "roofAge"),
                LivingAreaSqm = Integer(details, "livingAreaSqm"),
                Security = PolicyDocumentCodes.ParseAlarm(Text(details, "security")),
                LeakProtection = Flag(details, "leakProtection"),
                HasPool = Flag(details, "hasPool"),
                HasFuelTank = Flag(details, "hasFuelTank"),
                FloodZone = PolicyDocumentCodes.ParseFloodZone(Text(details, "floodZone")),
                InsuranceToValuePercent = Amount(details, "insuranceToValuePercent"),
                Address = LocationAddress(details["address"] as JsonObject),
            }),
            _ => Trip(source, details),
        };
    }

    /// <summary>The details of a trip, where the lists the document requires must be lists of codes and ids.</summary>
    private static Result<InsuredObject> Trip(PolicyDocumentObject source, JsonObject details)
    {
        List<string>? destinations = Texts(details, "destinationCountries");
        List<Guid>? travellers = Identities(details, "travellerPartyIds");
        if (destinations is null || travellers is null)
        {
            return Invalid<InsuredObject>(
                $"The details of trip {source.ObjectId} are not the lists of codes and parties the document declares.");
        }

        return Result.Success<InsuredObject>(new Trip
        {
            ObjectId = source.ObjectId,
            ExternalRef = source.ExternalRef,
            SumInsured = source.SumInsured,
            DestinationCountries = destinations,
            StartDate = Day(details, "startDate"),
            EndDate = Day(details, "endDate"),
            TripCost = Amount(details, "tripCost"),
            TripType = PolicyDocumentCodes.ParseTripType(Text(details, "tripType")),
            Purpose = PolicyDocumentCodes.ParseTripPurpose(Text(details, "purpose")),
            HasCruise = Flag(details, "hasCruise") ?? false,
            Activities = PolicyDocumentCodes.ParseSportLevel(Text(details, "activities")),
            TravellerPartyIds = travellers,
        });
    }

    /// <summary>A selected coverage with its limits and its deductibles.</summary>
    internal static Result<Coverage> Coverage(PolicyDocumentCoverage source)
    {
        CoverageCategory? category = PolicyDocumentCodes.ParseCategory(source.Category);
        if (category is not { } parsedCategory)
        {
            return Invalid<Coverage>($"The document has no usable category for {source.CoverageCode}.");
        }

        CoverageScope? scope = PolicyDocumentCodes.ParseScope(source.AppliesTo);
        if (scope is not { } parsedScope)
        {
            return Invalid<Coverage>($"The document has no usable appliesTo for {source.CoverageCode}.");
        }

        CoverageStatus? status = PolicyDocumentCodes.ParseCoverageStatus(source.Status);
        if (status is not { } parsedStatus)
        {
            return Invalid<Coverage>($"The document has no usable status for {source.CoverageCode}.");
        }

        List<Limit> limits = [];
        foreach (PolicyDocumentLimit limit in source.Limits)
        {
            LimitScope? limitScope = PolicyDocumentCodes.ParseLimitScope(limit.Scope);
            if (limitScope is not { } parsedLimitScope)
            {
                return Invalid<Coverage>($"A limit of {source.CoverageCode} has no usable scope '{limit.Scope}'.");
            }

            limits.Add(new Limit(
                parsedLimitScope,
                limit.Amount,
                limit.DerivedFrom is { } derived
                    ? new DerivedFrom(derived.CoverageCode, derived.Percent)
                    : null));
        }

        List<Deductible> deductibles = [];
        foreach (PolicyDocumentDeductible deductible in source.Deductibles)
        {
            DeductibleType? type = PolicyDocumentCodes.ParseDeductibleType(deductible.Type);
            DeductibleBasis? basis = PolicyDocumentCodes.ParseDeductibleBasis(deductible.Basis);
            if (type is not { } parsedType || basis is not { } parsedBasis)
            {
                return Invalid<Coverage>(
                    $"A deductible of {source.CoverageCode} has no usable type or basis.");
            }

            deductibles.Add(new Deductible(parsedType, deductible.Amount, parsedBasis, deductible.Group));
        }

        return Result.Success(new Coverage
        {
            CoverageId = source.CoverageId,
            Code = source.CoverageCode,
            NameSnapshot = source.NameSnapshot,
            Category = parsedCategory,
            Scope = parsedScope,
            ObjectId = source.ObjectId,
            Status = parsedStatus,
            SelectedAt = source.SelectedAt,
            Limits = limits,
            Deductibles = deductibles,
        });
    }

    /// <summary>An answer, in the type of the question it answered.</summary>
    internal static Result<UnderwritingAnswer> Answer(PolicyDocumentAnswer source, LineDefinition line)
    {
        QuestionDefinition? question = line.FindQuestion(source.QuestionCode);
        if (question is null)
        {
            return Invalid<UnderwritingAnswer>(
                $"The document answers {source.QuestionCode}, which {line.Code} does not ask.");
        }

        if (source.QuestionVersion != question.Version)
        {
            return Invalid<UnderwritingAnswer>(
                $"The document answers version {source.QuestionVersion} of {source.QuestionCode}; the catalog asks version {question.Version}.");
        }

        Result<UnderwritingValue> value = Value(source.Value, question.AnswerType, source.QuestionCode);
        if (value.IsFailure)
        {
            return Result.Failure<UnderwritingAnswer>(value.Error!);
        }

        return Result.Success(new UnderwritingAnswer
        {
            QuestionCode = source.QuestionCode,
            QuestionVersion = source.QuestionVersion,
            ObjectId = source.ObjectId,
            PartyId = source.PartyId,
            Value = value.Value,
            AnsweredAt = MomentRecorded(source.AnsweredAt),
        });
    }

    /// <summary>
    /// The moment an answer was given, or <see langword="null"/> when the file records none.
    /// </summary>
    /// <remarks>
    /// The document declares a moment for every answer (§ schema <c>answeredAt</c>, required), so a content
    /// whose answer carries none — a seeded policy, or any content built without a clock — writes the default
    /// moment. Reading that back as a moment would date every such answer to year 1, and the age of a driver
    /// counted from it falls in no band the catalog prices. The file cannot say "not recorded"; the model can,
    /// and this is where the two meet.
    /// </remarks>
    private static DateTimeOffset? MomentRecorded(DateTimeOffset answeredAt) =>
        answeredAt == default ? null : answeredAt;

    /// <summary>The answer as the type of its question names it.</summary>
    private static Result<UnderwritingValue> Value(JsonNode value, AnswerType answerType, string questionCode) =>
        answerType switch
        {
            AnswerType.YesNo => value is JsonValue flag && flag.TryGetValue(out bool answered)
                ? Result.Success<UnderwritingValue>(new BooleanValue(answered))
                : Invalid<UnderwritingValue>($"The answer to {questionCode} is not a yes or a no."),
            AnswerType.Choice or AnswerType.Country or AnswerType.Text =>
                value is JsonValue text && text.TryGetValue(out string? answered)
                    ? Result.Success<UnderwritingValue>(new TextValue(answered))
                    : Invalid<UnderwritingValue>($"The answer to {questionCode} is not text."),
            AnswerType.WholeNumber or AnswerType.Money =>
                value is JsonValue number && number.TryGetValue(out decimal answered)
                    ? Result.Success<UnderwritingValue>(new NumberValue(answered))
                    : Invalid<UnderwritingValue>($"The answer to {questionCode} is not a number."),
            AnswerType.Date => value is JsonValue day && day.TryGetValue(out string? written) && TryDay(written, out DateOnly answered)
                ? Result.Success<UnderwritingValue>(new DateValue(answered))
                : Invalid<UnderwritingValue>($"The answer to {questionCode} is not a calendar day."),
            AnswerType.DateRange => Range(value, questionCode),
            AnswerType.CountryList => value is JsonArray countries && Strings(countries) is { } codes
                ? Result.Success<UnderwritingValue>(new TextListValue(codes))
                : Invalid<UnderwritingValue>($"The answer to {questionCode} is not a list of countries."),
            AnswerType.PartyReference => value is JsonValue reference && reference.TryGetValue(out string? party) && Guid.TryParse(party, out Guid partyId)
                ? Result.Success<UnderwritingValue>(new PartyReferenceValue(partyId))
                : Invalid<UnderwritingValue>($"The answer to {questionCode} does not name a party."),
            AnswerType.PartyList => value is JsonArray parties && Guids(parties) is { } ids
                ? Result.Success<UnderwritingValue>(new PartyListValue(ids))
                : Invalid<UnderwritingValue>($"The answer to {questionCode} is not a list of parties."),
            _ => Invalid<UnderwritingValue>($"The question {questionCode} has no answer type of the document."),
        };

    /// <summary>A period answer, from its first to its last day.</summary>
    private static Result<UnderwritingValue> Range(JsonNode value, string questionCode) =>
        value is JsonObject range
        && Text(range, "from") is { } from && TryDay(from, out DateOnly first)
        && Text(range, "to") is { } to && TryDay(to, out DateOnly last)
            ? Result.Success<UnderwritingValue>(new DateRangeValue(first, last))
            : Invalid<UnderwritingValue>($"The answer to {questionCode} is not a period.");

    /// <summary>The address of a party.</summary>
    private static Address? Address(PolicyDocumentAddress? source) =>
        source is null
            ? null
            : new Address(source.Country, source.City, source.Street, source.PostalCode);

    /// <summary>The address of a property location, or <see langword="null"/> when incomplete.</summary>
    private static Address? LocationAddress(JsonObject? source)
    {
        if (source is null)
        {
            return null;
        }

        string? country = Text(source, "country");
        string? city = Text(source, "city");
        string? street = Text(source, "street");
        string? postalCode = Text(source, "postalCode");

        return country is null || city is null || street is null || postalCode is null
            ? null
            : new Address(country, city, street, postalCode);
    }

    /// <summary>A text detail of an object.</summary>
    private static string? Text(JsonObject details, string name) =>
        details.TryGetPropertyValue(name, out JsonNode? node)
        && node is JsonValue value
        && value.TryGetValue(out string? text)
            ? text
            : null;

    /// <summary>An integer detail of an object.</summary>
    private static int? Integer(JsonObject details, string name) =>
        details.TryGetPropertyValue(name, out JsonNode? node)
        && node is JsonValue value
        && value.TryGetValue(out int number)
            ? number
            : null;

    /// <summary>A money detail of an object.</summary>
    private static decimal? Amount(JsonObject details, string name) =>
        details.TryGetPropertyValue(name, out JsonNode? node)
        && node is JsonValue value
        && value.TryGetValue(out decimal number)
            ? number
            : null;

    /// <summary>A boolean detail of an object.</summary>
    private static bool? Flag(JsonObject details, string name) =>
        details.TryGetPropertyValue(name, out JsonNode? node)
        && node is JsonValue value
        && value.TryGetValue(out bool flag)
            ? flag
            : null;

    /// <summary>A calendar day detail of an object.</summary>
    private static DateOnly? Day(JsonObject details, string name) =>
        Text(details, name) is { } written && TryDay(written, out DateOnly day) ? day : null;

    /// <summary>A list of codes of an object, or <see langword="null"/> when the value is not one.</summary>
    private static List<string>? Texts(JsonObject details, string name) =>
        !details.TryGetPropertyValue(name, out JsonNode? node)
            ? []
            : node is JsonArray array ? Strings(array) : null;

    /// <summary>A list of identities of an object, or <see langword="null"/> when the value is not one.</summary>
    private static List<Guid>? Identities(JsonObject details, string name) =>
        !details.TryGetPropertyValue(name, out JsonNode? node)
            ? []
            : node is JsonArray array ? Guids(array) : null;

    /// <summary>The strings of a JSON array, or <see langword="null"/> when an item is not a string.</summary>
    private static List<string>? Strings(JsonArray array)
    {
        List<string> values = [];
        foreach (JsonNode? item in array)
        {
            if (item is not JsonValue value || !value.TryGetValue(out string? text) || text is null)
            {
                return null;
            }

            values.Add(text);
        }

        return values;
    }

    /// <summary>The identities of a JSON array, or <see langword="null"/> when an item is not an identity.</summary>
    private static List<Guid>? Guids(JsonArray array)
    {
        List<Guid> values = [];
        foreach (JsonNode? item in array)
        {
            if (item is not JsonValue value
                || !value.TryGetValue(out string? text)
                || !Guid.TryParse(text, out Guid id))
            {
                return null;
            }

            values.Add(id);
        }

        return values;
    }

    /// <summary>Whether the text is a calendar day of the document.</summary>
    private static bool TryDay(string value, out DateOnly day) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    /// <summary>A refusal of the reader.</summary>
    private static Result<T> Invalid<T>(string message) =>
        Result.Failure<T>(Error.Of(DocumentErrors.Invalid, message));
}
