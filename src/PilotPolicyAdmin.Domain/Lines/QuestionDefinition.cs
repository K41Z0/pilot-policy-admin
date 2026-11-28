using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>The type of answer a question expects (docs/policy-document.md §2, underwriting).</summary>
public enum AnswerType
{
    /// <summary>A yes or no.</summary>
    YesNo = 0,

    /// <summary>One of the options the question publishes.</summary>
    Choice = 1,

    /// <summary>A whole number.</summary>
    WholeNumber = 2,

    /// <summary>An amount of money.</summary>
    Money = 3,

    /// <summary>A calendar day.</summary>
    Date = 4,

    /// <summary>A period, from a day to a day.</summary>
    DateRange = 5,

    /// <summary>One country, as an ISO 3166-1 alpha-2 code.</summary>
    Country = 6,

    /// <summary>A list of countries.</summary>
    CountryList = 7,

    /// <summary>One party of the policy.</summary>
    PartyReference = 8,

    /// <summary>A list of parties of the policy.</summary>
    PartyList = 9,

    /// <summary>Free text.</summary>
    Text = 10,
}

/// <summary>What an answer to a question does (docs/rating-model-v1.md §4).</summary>
public enum QuestionEffectKind
{
    /// <summary>The answer activates a factor of the line.</summary>
    Factor = 0,

    /// <summary>The answer sends the policy to manual review; it cannot be bound automatically.</summary>
    Refer = 1,

    /// <summary>The answer declines the risk; the policy cannot be bound.</summary>
    Decline = 2,

    /// <summary>The answer requires a coverage to be selected.</summary>
    RequireCoverage = 3,
}

/// <summary>
/// One effect of an answer, as data (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// A sentence in a text field cannot be enforced, so an effect is structured: the kind, the answer that
/// triggers it, and what it names — a factor, a coverage, or the reason code of a referral or a decline.
/// An effect fires when the answer equals <paramref name="AnswerKey"/> or, where the trigger is a
/// threshold, when the answer is at least <paramref name="MinimumValue"/>. An effect with neither fires on
/// any answer to the question.
/// </remarks>
public sealed record QuestionEffect
{
    /// <summary>What the answer does.</summary>
    public required QuestionEffectKind Kind { get; init; }

    /// <summary>The answer key that fires the effect, for an answer that names one.</summary>
    public string? AnswerKey { get; init; }

    /// <summary>
    /// The threshold that fires the effect, in the unit of the answer: the value of a number, the days of a
    /// period, the years of the oldest party a list names, the years of the party a reference names.
    /// </summary>
    public decimal? MinimumValue { get; init; }

    /// <summary>The factor code or coverage code the effect names.</summary>
    public string? Target { get; init; }

    /// <summary>The stable reason code of a referral or a decline.</summary>
    public ErrorCode? Reason { get; init; }
}

/// <summary>
/// A condition under which a question is asked (docs/policy-document.md §2, underwriting).
/// </summary>
/// <remarks>
/// The condition names another question and the answers that show this one, for example the distance to
/// work is asked only when the vehicle is used for the commute. A hidden question is not required.
/// </remarks>
/// <param name="QuestionCode">The question whose answer decides.</param>
/// <param name="AnswerKeys">The answers that show the question.</param>
public sealed record AnswerCondition(string QuestionCode, IReadOnlyList<string> AnswerKeys);

/// <summary>
/// A question of the line, with when it is asked and what its answer does
/// (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// The question is versioned: an answer records the version it answered, and after the question changes
/// the answer to the old version is not reused. <paramref name="RequiredFrom"/> is the first status at
/// which the question must be answered — a question required at bind may still be blank while the policy
/// is a quote.
/// </remarks>
public sealed record QuestionDefinition
{
    /// <summary>The code of the question, unique inside the line.</summary>
    public required string Code { get; init; }

    /// <summary>The wording of the question in the language of the catalog.</summary>
    public required string Label { get; init; }

    /// <summary>The version of the question; answers record it.</summary>
    public required int Version { get; init; }

    /// <summary>The type of answer the question expects.</summary>
    public required AnswerType AnswerType { get; init; }

    /// <summary>The first status at which an answer is required.</summary>
    public required PolicyStatus RequiredFrom { get; init; }

    /// <summary>The options of an enumeration question.</summary>
    public IReadOnlyList<string> Options { get; init; } = [];

    /// <summary>The condition under which the question is asked, if it is a follow-up question.</summary>
    public AnswerCondition? ShowWhen { get; init; }

    /// <summary>The effects of an answer, in catalog order.</summary>
    public IReadOnlyList<QuestionEffect> Effects { get; init; } = [];

    /// <summary>
    /// Whether the question is asked. A question that is switched off keeps the answers already given in
    /// the history of the draft but is no longer required.
    /// </summary>
    public bool Active { get; init; } = true;
}
