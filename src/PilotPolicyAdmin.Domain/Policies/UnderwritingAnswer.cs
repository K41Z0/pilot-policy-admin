using System.Globalization;

namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>
/// The answer to an underwriting question, typed by the question's answer type
/// (docs/policy-document.md §2, underwriting).
/// </summary>
/// <remarks>
/// An answer is a value, not a string: the document carries a boolean as a boolean and a date range as a
/// pair of dates, and a rule reads the value it expects. <see cref="Matches"/> is the comparison a
/// catalog makes — a question condition or an effect names the answer that triggers it — and it is
/// deliberately narrow: only the answer types a condition can name (an option, a boolean, a number) match.
/// </remarks>
public abstract record UnderwritingValue
{
    /// <summary>Whether this answer is the value the catalog names.</summary>
    /// <param name="key">The answer key of the catalog: an option, <c>true</c>/<c>false</c>, or a number.</param>
    public abstract bool Matches(string key);
}

/// <summary>A yes or no answer.</summary>
/// <param name="Value">The answer.</param>
public sealed record BooleanValue(bool Value) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) =>
        string.Equals(key, Value ? "true" : "false", StringComparison.Ordinal);
}

/// <summary>A numeric answer: an integer for an integer question, money for a money question.</summary>
/// <param name="Value">The answer.</param>
public sealed record NumberValue(decimal Value) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) =>
        decimal.TryParse(key, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal expected)
        && expected == Value;
}

/// <summary>A text answer: the chosen option of an enumeration, a country code, or free text.</summary>
/// <param name="Value">The answer, as the catalog keys it.</param>
public sealed record TextValue(string Value) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) => string.Equals(key, Value, StringComparison.Ordinal);
}

/// <summary>A calendar day answer.</summary>
/// <param name="Value">The answer.</param>
public sealed record DateValue(DateOnly Value) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) => false;
}

/// <summary>A period answer, for example the dates of a trip.</summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
public sealed record DateRangeValue(DateOnly From, DateOnly To) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) => false;
}

/// <summary>An answer that names one party of the policy.</summary>
/// <param name="PartyId">The party.</param>
public sealed record PartyReferenceValue(Guid PartyId) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) => false;
}

/// <summary>An answer that names parties of the policy, for example the travellers of a trip.</summary>
/// <param name="PartyIds">The parties.</param>
public sealed record PartyListValue(IReadOnlyList<Guid> PartyIds) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) => false;
}

/// <summary>An answer that is a list of codes, for example the destination countries of a trip.</summary>
/// <param name="Values">The codes.</param>
public sealed record TextListValue(IReadOnlyList<string> Values) : UnderwritingValue
{
    /// <inheritdoc />
    public override bool Matches(string key) => false;
}

/// <summary>
/// One answer to the questions of the catalog version of the policy
/// (docs/policy-document.md §2, underwriting).
/// </summary>
/// <remarks>
/// The answer records the version of the question it answered: after a question changes, an answer to the
/// old version is not an answer to the new one, and the validator says so instead of reusing it. An answer
/// belongs to a question code and, where the question asks about one subject, to the object or party it
/// is about — that triple is its identity in the draft.
/// </remarks>
public sealed record UnderwritingAnswer
{
    /// <summary>The code of the question in the catalog version of the policy.</summary>
    public required string QuestionCode { get; init; }

    /// <summary>The version of the question this answer was given to.</summary>
    public required int QuestionVersion { get; init; }

    /// <summary>The insured object the answer is about, where the question asks about one.</summary>
    public Guid? ObjectId { get; init; }

    /// <summary>The party the answer is about, where the question asks about one.</summary>
    public Guid? PartyId { get; init; }

    /// <summary>The answer.</summary>
    public required UnderwritingValue Value { get; init; }

    /// <summary>The moment the answer was given.</summary>
    public DateTimeOffset? AnsweredAt { get; init; }
}
