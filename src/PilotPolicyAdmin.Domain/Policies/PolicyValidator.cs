using System.Globalization;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>
/// The rules a draft must satisfy at a status (docs/policy-rules.md).
/// </summary>
/// <remarks>
/// <para>
/// The validator is a pure function of the draft and the catalog: no clock, no store, no opinion about who
/// asks. It answers with every finding rather than the first, because a reader wants the list of what is
/// missing, while <see cref="Policy.Bind"/> wants a single reason to refuse.
/// </para>
/// <para>
/// Each rule is declared once with the status it applies from, and it is checked from that status onward: a
/// rule of bind does not fire on a quote that is still being filled in. The levels are the ones
/// docs/policy-rules.md gives — a block stops the policy, a referral keeps it a quote and sends it to manual
/// review, a warning is a finding a person reads.
/// </para>
/// </remarks>
public static partial class PolicyValidator
{
    private static readonly PolicyRule[] Rules =
    [
        new(PolicyStatus.Quote, CheckPolicy),
        new(PolicyStatus.Quote, CheckParties),
        new(PolicyStatus.Bound, CheckPartyIdentity),
        new(PolicyStatus.Quote, CheckObjects),
        new(PolicyStatus.Quote, CheckCoverages),
        new(PolicyStatus.Quote, CheckLimits),
        new(PolicyStatus.Quote, CheckDeductibles),
        new(PolicyStatus.Quote, CheckTerm),
        new(PolicyStatus.Quote, CheckAnswers),
        new(PolicyStatus.Quote, CheckAnswerEffects),
        new(PolicyStatus.Bound, CheckMoments),
    ];

    /// <summary>Validates the draft against the catalog version, for the given status.</summary>
    /// <param name="policy">The draft.</param>
    /// <param name="line">The catalog version the draft is validated against.</param>
    /// <param name="stage">The status the draft is validated for: its own, or the one it is about to reach.</param>
    /// <returns>Every finding, in rule order.</returns>
    /// <exception cref="ArgumentNullException">The draft or the line is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The stage is earlier than the status of the draft: a policy is never validated for going back.
    /// </exception>
    public static PolicyValidationReport Validate(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(line);
        if (stage < policy.Status)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stage),
                stage,
                "A policy is validated for its own status or a later one.");
        }

        List<PolicyIssue> issues = [];
        foreach (PolicyRule rule in Rules)
        {
            if (stage >= rule.From)
            {
                issues.AddRange(rule.Check(policy, line, stage));
            }
        }

        return new PolicyValidationReport(issues);
    }

    /// <summary>A finding that stops the policy.</summary>
    private static PolicyIssue Block(string code, string? subject = null, Guid? subjectId = null) =>
        new(ErrorCode.Create(code), ValidationLevel.Block, subject, subjectId);

    /// <summary>A finding that keeps the policy a quote and sends it to manual review.</summary>
    private static PolicyIssue Refer(string code, string? subject = null) =>
        new(ErrorCode.Create(code), ValidationLevel.Refer, subject);

    /// <summary>A finding a person reads; it does not stop the policy.</summary>
    private static PolicyIssue Warn(string code, string? subject = null, Guid? subjectId = null) =>
        new(ErrorCode.Create(code), ValidationLevel.Warn, subject, subjectId);

    /// <summary>Whether the answer is the value the effect names.</summary>
    private static bool IsTriggered(QuestionEffect effect, UnderwritingAnswer answer, Policy policy)
    {
        bool matchesKey = effect.AnswerKey is null || answer.Value.Matches(effect.AnswerKey);
        bool matchesThreshold = effect.MinimumValue is not { } minimum
            || (Threshold(answer, policy) is { } value && value >= minimum);
        return matchesKey && matchesThreshold;
    }

    /// <summary>
    /// The number a threshold is compared against, in the unit of the answer: the answer itself for a
    /// number, the days of a period, the years of the oldest party the answer names. A threshold on a type
    /// that has no such number never fires.
    /// </summary>
    private static decimal? Threshold(UnderwritingAnswer answer, Policy policy)
    {
        switch (answer.Value)
        {
            case NumberValue number:
                return number.Value;
            case DateRangeValue range:
                return range.To.DayNumber - range.From.DayNumber + 1;
            case PartyReferenceValue reference:
                return policy.FindParty(reference.PartyId) is { } party ? AgeOf(party, answer, policy) : null;
            case PartyListValue list:
                if (list.PartyIds.Count == 0)
                {
                    return null;
                }

                return list.PartyIds
                    .Select(partyId => policy.FindParty(partyId))
                    .OfType<Party>()
                    .Select(party => AgeOf(party, answer, policy))
                    .DefaultIfEmpty(0m)
                    .Max();
            default:
                return null;
        }
    }

    /// <summary>
    /// The age of a party at the moment the answer was given, or at the quote date when the moment is not
    /// recorded: an age without a reference day is not a number.
    /// </summary>
    private static decimal AgeOf(Party party, UnderwritingAnswer answer, Policy policy)
    {
        if (party.DateOfBirth is not { } birth)
        {
            return 0m;
        }

        DateOnly on = answer.AnsweredAt is { } answeredAt
            ? DateOnly.FromDateTime(answeredAt.UtcDateTime)
            : policy.QuoteDate;
        int years = on.Year - birth.Year;
        if (birth > on.AddYears(-years))
        {
            years--;
        }

        return years;
    }

    /// <summary>Whether a question is asked, given the answers that decide its condition.</summary>
    private static bool IsShown(QuestionDefinition question, Policy policy)
    {
        if (question.ShowWhen is not { } condition)
        {
            return true;
        }

        return policy.Answers
            .Where(answer => string.Equals(answer.QuestionCode, condition.QuestionCode, StringComparison.Ordinal))
            .Any(answer => condition.AnswerKeys.Any(key => answer.Value.Matches(key)));
    }

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool IsBlank(string? value) => string.IsNullOrWhiteSpace(value);

    /// <summary>One rule: the status it applies from, and what it checks.</summary>
    private sealed record PolicyRule(
        PolicyStatus From,
        Func<Policy, LineDefinition, PolicyStatus, IEnumerable<PolicyIssue>> Check);
}
