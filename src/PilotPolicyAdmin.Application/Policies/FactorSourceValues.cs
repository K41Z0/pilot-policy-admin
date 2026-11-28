using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// The value of every factor source the line prices a coverage from (docs/rating-model-v1.md §3, step 5a).
/// </summary>
/// <remarks>
/// <para>
/// A factor's source is a name the catalog publishes and a value the application knows: an answer, a detail
/// of the insured object, a count, or the sum of two answers. This class is the vocabulary of those names —
/// the same grammar for every line — so a new line adds data and translations, not a resolver of its own.
/// The grammar is:
/// </para>
/// <list type="bullet">
/// <item><c>Q_&lt;CODE&gt;</c> — the answer to that question: its key, its number, the days of its period,
/// the age of the oldest party it names, or the zone of the countries it lists.</item>
/// <item><c>policy.planCode</c> — the plan of the policy.</item>
/// <item><c>policy.objects(&lt;TYPE&gt;).count</c> — how many objects of that kind the policy insures.</item>
/// <item><c>&lt;subject&gt;.&lt;detail&gt;</c> — a detail of the insured object: <c>vehicle.costNew</c>,
/// <c>vehicle.age</c>, <c>vehicle.safety</c>, <c>vehicle.antiTheft</c>, <c>location.protectionClass</c>,
/// <c>location.insuranceToValuePercent</c>, <c>trip.tripType</c>, <c>trip.travellers.count</c>, and the
/// driver the line's party-reference question names: <c>driver.age</c>, <c>driver.licenseYears</c>.</item>
/// <item><c>A + B</c> — the sum of two sources. The catalog has no arithmetic of its own, so the sum is
/// here, and a choice inside a sum carries the points <see cref="ChoicePoints"/> publishes.</item>
/// </list>
/// <para>
/// A fact the draft does not carry is a failure naming the source rather than a zero: a missing value priced
/// as zero would quietly discount a policy, and the wizard can only tell the reader what to fill in if it is
/// told which source is missing.
/// </para>
/// </remarks>
internal static class FactorSourceValues
{
    /// <summary>
    /// The points a choice answer carries inside a sum. The catalog publishes the bands of the sum, not the
    /// weight of each choice, so the pilot keeps the mapping here; a catalog version should publish it
    /// beside the bands, and then this table goes.
    /// </summary>
    private static readonly Dictionary<string, decimal> ChoicePoints = new(StringComparer.Ordinal)
    {
        ["NONE"] = 0m,
        ["MINOR"] = 1m,
        ["MAJOR"] = 3m,
    };

    /// <summary>The value of every factor that prices the coverage, keyed by the factor's source.</summary>
    /// <param name="draft">The draft with its objects and answers.</param>
    /// <param name="line">The catalog version of the draft.</param>
    /// <param name="coverageCode">The coverage being priced.</param>
    internal static Result<IReadOnlyDictionary<string, FactorValue>> Resolve(
        Policy draft,
        LineDefinition line,
        string coverageCode)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageCode);

        Dictionary<string, FactorValue> values = new(StringComparer.Ordinal);
        foreach (FactorDefinition factor in line.Factors)
        {
            if (!factor.Prices(coverageCode))
            {
                continue;
            }

            Result<FactorValue> value = Resolve(draft, line, factor);
            if (value.IsFailure)
            {
                return Result.Failure<IReadOnlyDictionary<string, FactorValue>>(value.Error!);
            }

            values[factor.Source] = value.Value;
        }

        return Result.Success<IReadOnlyDictionary<string, FactorValue>>(values);
    }

    /// <summary>The value of one factor's source.</summary>
    private static Result<FactorValue> Resolve(Policy draft, LineDefinition line, FactorDefinition factor)
    {
        string[] terms = factor.Source.Split(
            '+',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (terms.Length == 1)
        {
            return ResolveTerm(draft, line, factor, factor.Source);
        }

        decimal sum = 0m;
        foreach (string term in terms)
        {
            Result<decimal> number = ResolveNumber(draft, line, factor, term);
            if (number.IsFailure)
            {
                return Result.Failure<FactorValue>(number.Error!);
            }

            sum += number.Value;
        }

        return Result.Success(FactorValue.FromNumber(sum));
    }

    /// <summary>The value of one term of a source, as a key or as a number.</summary>
    private static Result<FactorValue> ResolveTerm(Policy draft, LineDefinition line, FactorDefinition factor, string term)
    {
        if (term.StartsWith("Q_", StringComparison.Ordinal))
        {
            return FromAnswer(draft, factor, term);
        }

        if (string.Equals(term, "policy.planCode", StringComparison.Ordinal))
        {
            return draft.PlanCode is { } plan
                ? Result.Success(FactorValue.FromChoice(plan))
                : Unresolved(factor, term, "the policy carries no plan code");
        }

        if (term.StartsWith("policy.objects(", StringComparison.Ordinal))
        {
            return CountObjects(draft, factor, term);
        }

        return ResolveObjectDetail(draft, line, factor, term);
    }

    /// <summary>The numeric value of one term, for a source that sums terms.</summary>
    private static Result<decimal> ResolveNumber(Policy draft, LineDefinition line, FactorDefinition factor, string term)
    {
        Result<FactorValue> value = ResolveTerm(draft, line, factor, term);
        if (value.IsFailure)
        {
            return Result.Failure<decimal>(value.Error!);
        }

        if (value.Value.Number is { } number)
        {
            return Result.Success(number);
        }

        if (value.Value.Choice is { } key && ChoicePoints.TryGetValue(key, out decimal points))
        {
            return Result.Success(points);
        }

        return Result.Failure<decimal>(Error.Of(
            DraftRequestErrors.SourceUnresolved,
            $"The source {term} of {factor.Code} carries no number."));
    }

    /// <summary>The value of an answer, in the unit the factor bands read.</summary>
    private static Result<FactorValue> FromAnswer(Policy draft, FactorDefinition factor, string questionCode)
    {
        UnderwritingAnswer? answer = draft.Answers.FirstOrDefault(candidate =>
            string.Equals(candidate.QuestionCode, questionCode, StringComparison.Ordinal));

        if (answer is null)
        {
            return Unresolved(factor, questionCode, "the draft has no answer to that question");
        }

        DateOnly on = DraftRatingRequest.ReferenceDay(answer, draft);

        switch (answer.Value)
        {
            case TextValue text:
                return Result.Success(FactorValue.FromChoice(text.Value));

            case BooleanValue boolean:
                return Result.Success(FactorValue.FromChoice(boolean.Value ? "true" : "false"));

            case NumberValue number:
                return Result.Success(FactorValue.FromNumber(number.Value));

            case DateRangeValue range:
                return Result.Success(FactorValue.FromNumber(range.To.DayNumber - range.From.DayNumber + 1));

            case PartyReferenceValue reference:
                return Age(draft, factor, questionCode, reference.PartyId, on);

            case PartyListValue list when list.PartyIds.Count > 0:
                return OldestAge(draft, factor, questionCode, list.PartyIds, on);

            case TextListValue countries when countries.Values.Count > 0:
                return Result.Success(FactorValue.FromChoice(DestinationZones.Highest(countries.Values)));

            default:
                return Unresolved(factor, questionCode, "the answer is of a type no factor bands");
        }
    }

    /// <summary>The age of the party an answer names.</summary>
    private static Result<FactorValue> Age(
        Policy draft,
        FactorDefinition factor,
        string questionCode,
        Guid partyId,
        DateOnly on)
    {
        Party? party = draft.FindParty(partyId);
        if (party is null)
        {
            return Unresolved(factor, questionCode, "the answer names a party the draft does not carry");
        }

        return Result.Success(FactorValue.FromNumber(DraftRatingRequest.AgeAt(party, on)));
    }

    /// <summary>The age of the oldest party a list answer names.</summary>
    private static Result<FactorValue> OldestAge(
        Policy draft,
        FactorDefinition factor,
        string questionCode,
        IReadOnlyList<Guid> partyIds,
        DateOnly on)
    {
        List<int> ages = [];
        foreach (Guid partyId in partyIds)
        {
            Party? party = draft.FindParty(partyId);
            if (party is null)
            {
                return Unresolved(factor, questionCode, "the answer names a party the draft does not carry");
            }

            ages.Add(DraftRatingRequest.AgeAt(party, on));
        }

        return Result.Success(FactorValue.FromNumber(ages.Max()));
    }

    /// <summary>The number of objects of a kind the policy insures.</summary>
    private static Result<FactorValue> CountObjects(Policy draft, FactorDefinition factor, string term)
    {
        int open = term.IndexOf('(', StringComparison.Ordinal);
        int close = term.IndexOf(')', StringComparison.Ordinal);
        if (open < 0 || close < open)
        {
            return Unresolved(factor, term, "the source does not name an object type");
        }

        string typeName = term[(open + 1)..close];
        if (!Enum.TryParse(typeName, ignoreCase: true, out InsuredObjectType objectType))
        {
            return Unresolved(factor, term, $"the object type {typeName} is not one the policy insures");
        }

        return Result.Success(FactorValue.FromNumber(draft.Objects.Count(item => item.ObjectType == objectType)));
    }

    /// <summary>The value of a detail of the insured object.</summary>
    private static Result<FactorValue> ResolveObjectDetail(
        Policy draft,
        LineDefinition line,
        FactorDefinition factor,
        string source)
    {
        int dot = source.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0)
        {
            return Unresolved(factor, source, "the source is not a name the application knows");
        }

        string subject = source[..dot];
        string detail = source[(dot + 1)..];

        return subject switch
        {
            "vehicle" => VehicleDetail(draft, factor, source, detail),
            "location" => LocationDetail(draft, factor, source, detail),
            "trip" => TripDetail(draft, factor, source, detail),
            "driver" => DriverDetail(draft, line, factor, source, detail),
            _ => Unresolved(factor, source, $"the subject {subject} is not one the policy insures"),
        };
    }

    /// <summary>
    /// The value of a detail of the driver: the age and the driving experience of the party the line's
    /// party-reference answer names. The catalog asks who drives and reads a number; the derivation from a
    /// date of birth to an age is the application's knowledge, not the engine's.
    /// </summary>
    private static Result<FactorValue> DriverDetail(
        Policy draft,
        LineDefinition line,
        FactorDefinition factor,
        string source,
        string detail)
    {
        QuestionDefinition? naming = line.Questions.FirstOrDefault(question =>
            question.AnswerType == AnswerType.PartyReference);

        if (naming is null)
        {
            return Unresolved(factor, source, "the line asks no question that names the driver");
        }

        UnderwritingAnswer? answer = draft.Answers.FirstOrDefault(candidate =>
            string.Equals(candidate.QuestionCode, naming.Code, StringComparison.Ordinal));

        if (answer?.Value is not PartyReferenceValue reference || draft.FindParty(reference.PartyId) is not { } driver)
        {
            return Unresolved(factor, source, "the draft names no driver");
        }

        DateOnly on = DraftRatingRequest.ReferenceDay(answer, draft);

        switch (detail)
        {
            case "age" when driver.DateOfBirth is { } birth:
                return Result.Success(FactorValue.FromNumber(DraftRatingRequest.AgeInYears(birth, on)));

            case "licenseYears" when driver.LicenseSince is { } since:
                return Result.Success(FactorValue.FromNumber(DraftRatingRequest.AgeInYears(since, on)));

            default:
                return Unresolved(factor, source, "the driver carries no such detail");
        }
    }

    /// <summary>The value of a detail of the vehicle.</summary>
    private static Result<FactorValue> VehicleDetail(Policy draft, FactorDefinition factor, string source, string detail)
    {
        if (draft.Objects.OfType<Vehicle>().FirstOrDefault() is not { } vehicle)
        {
            return Unresolved(factor, source, "the draft carries no vehicle");
        }

        switch (detail)
        {
            case "costNew":
                return vehicle.CostNew is { } cost
                    ? Result.Success(FactorValue.FromNumber(cost))
                    : Unresolved(factor, source, "the vehicle has no cost when new");

            case "age":
                DateOnly from = vehicle.PurchaseDate ?? (vehicle.Year is { } year ? new DateOnly(year, 1, 1) : default);
                return from == default
                    ? Unresolved(factor, source, "the vehicle has no purchase date and no year")
                    : Result.Success(FactorValue.FromNumber(DraftRatingRequest.AgeInYears(from, draft.QuoteDate)));

            case "safety":
                return vehicle.SafetyDevices is { } safety
                    ? Result.Success(FactorValue.FromChoice(SafetyKey(safety)))
                    : Unresolved(factor, source, "the vehicle carries no safety devices");

            case "antiTheft":
                return Result.Success(FactorValue.FromChoice(vehicle.AntiTheft ? "AT_YES" : "AT_NO"));

            default:
                return Unresolved(factor, source, "the vehicle has no such detail");
        }
    }

    /// <summary>The value of a detail of the dwelling.</summary>
    private static Result<FactorValue> LocationDetail(Policy draft, FactorDefinition factor, string source, string detail)
    {
        if (draft.Objects.OfType<PropertyLocation>().FirstOrDefault() is not { } location)
        {
            return Unresolved(factor, source, "the draft carries no property location");
        }

        switch (detail)
        {
            case "protectionClass":
                return location.ProtectionClass is { } protectionClass
                    ? Result.Success(FactorValue.FromNumber(protectionClass))
                    : Unresolved(factor, source, "the dwelling has no protection class");

            case "insuranceToValuePercent":
                return location.InsuranceToValuePercent is { } percent
                    ? Result.Success(FactorValue.FromChoice($"COIN_{DraftRatingRequest.Key(percent)}"))
                    : Unresolved(factor, source, "the dwelling has no share of the replacement cost");

            default:
                return Unresolved(factor, source, "the dwelling has no such detail");
        }
    }

    /// <summary>The value of a detail of the trip.</summary>
    private static Result<FactorValue> TripDetail(Policy draft, FactorDefinition factor, string source, string detail)
    {
        if (draft.Objects.OfType<Trip>().FirstOrDefault() is not { } trip)
        {
            return Unresolved(factor, source, "the draft carries no trip");
        }

        switch (detail)
        {
            case "tripType":
                return trip.TripType is { } tripType
                    ? Result.Success(FactorValue.FromChoice(tripType == TripType.Annual ? "TRIP_ANNUAL" : "TRIP_SINGLE"))
                    : Unresolved(factor, source, "the trip is neither single nor annual");

            case "travellers.count":
                return Result.Success(FactorValue.FromNumber(trip.TravellerPartyIds.Count));

            default:
                return Unresolved(factor, source, "the trip has no such detail");
        }
    }

    /// <summary>The key of the safety-device band.</summary>
    private static string SafetyKey(SafetyDevices devices) => devices switch
    {
        SafetyDevices.Full => "SAFE_FULL",
        SafetyDevices.Partial => "SAFE_PART",
        _ => "SAFE_NONE",
    };

    /// <summary>A failure naming the source the draft cannot supply.</summary>
    private static Result<FactorValue> Unresolved(FactorDefinition factor, string source, string reason) =>
        Result.Failure<FactorValue>(Error.Of(
            DraftRequestErrors.SourceUnresolved,
            $"The source {source} of {factor.Code} has no value: {reason}."));
}
