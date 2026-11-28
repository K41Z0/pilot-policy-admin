using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

public static partial class PolicyValidator
{
    /// <summary>
    /// The answers: each to a question the catalog version asks and to the current version of it, of the
    /// type the question expects, a usable value of that type, about a subject of this policy — and every
    /// question required at this status is answered.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckAnswers(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        foreach (UnderwritingAnswer answer in policy.Answers)
        {
            QuestionDefinition? question = line.FindQuestion(answer.QuestionCode);
            if (question is null)
            {
                yield return Block(PolicyRuleCodes.QuestionUnknown, answer.QuestionCode);
                continue;
            }

            if (answer.QuestionVersion != question.Version)
            {
                yield return Block(PolicyRuleCodes.AnswerStaleVersion, answer.QuestionCode);
                continue;
            }

            if (answer.ObjectId is not null && policy.FindObject(answer.ObjectId) is null)
            {
                yield return Block(PolicyRuleCodes.AnswerObjectUnknown, answer.QuestionCode);
            }

            if (answer.PartyId is { } partyId && policy.FindParty(partyId) is null)
            {
                yield return Block(PolicyRuleCodes.AnswerPartyUnknown, answer.QuestionCode);
            }

            foreach (PolicyIssue issue in CheckAnswerValue(policy, answer, question))
            {
                yield return issue;
            }
        }

        foreach (QuestionDefinition question in line.Questions)
        {
            if (!question.Active || question.RequiredFrom > stage || !IsShown(question, policy))
            {
                continue;
            }

            bool answered = policy.Answers.Any(answer =>
                string.Equals(answer.QuestionCode, question.Code, StringComparison.Ordinal));
            if (!answered)
            {
                yield return Block(PolicyRuleCodes.AnswerMissing, question.Code);
            }
        }
    }

    /// <summary>
    /// What the answers do: a referral keeps the policy a quote for manual review, a decline refuses the
    /// risk, and a required coverage is one the policy must carry (docs/policy-rules.md).
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckAnswerEffects(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        foreach (UnderwritingAnswer answer in policy.Answers)
        {
            QuestionDefinition? question = line.FindQuestion(answer.QuestionCode);
            if (question is null || question.Version != answer.QuestionVersion)
            {
                continue;
            }

            foreach (QuestionEffect effect in question.Effects)
            {
                if (!IsTriggered(effect, answer, policy))
                {
                    continue;
                }

                switch (effect.Kind)
                {
                    case QuestionEffectKind.Refer:
                        yield return WithReason(effect, Refer(PolicyRuleCodes.Referred, answer.QuestionCode));
                        break;
                    case QuestionEffectKind.Decline:
                        yield return WithReason(effect, Block(PolicyRuleCodes.Declined, answer.QuestionCode));
                        break;
                    case QuestionEffectKind.RequireCoverage:
                        if (!Carries(policy, effect.Target, answer.ObjectId))
                        {
                            yield return Block(PolicyRuleCodes.RequiredCoverageMissing, effect.Target);
                        }

                        break;
                    case QuestionEffectKind.Factor:
                        break;
                }
            }
        }
    }

    private static IEnumerable<PolicyIssue> CheckAnswerValue(
        Policy policy,
        UnderwritingAnswer answer,
        QuestionDefinition question)
    {
        UnderwritingValue value = answer.Value;
        if (!HasExpectedType(value, question.AnswerType))
        {
            yield return Block(PolicyRuleCodes.AnswerTypeMismatch, question.Code);
            yield break;
        }

        switch (value)
        {
            case TextValue text when question.AnswerType == AnswerType.Choice:
                if (!question.Options.Contains(text.Value, StringComparer.Ordinal))
                {
                    yield return Block(PolicyRuleCodes.AnswerOptionUnknown, question.Code);
                }

                break;
            case TextValue text when question.AnswerType == AnswerType.Country:
                if (!IsCountry(text.Value))
                {
                    yield return Block(PolicyRuleCodes.AnswerValueInvalid, question.Code);
                }

                break;
            case TextValue text:
                if (IsBlank(text.Value))
                {
                    yield return Block(PolicyRuleCodes.AnswerValueInvalid, question.Code);
                }

                break;
            case NumberValue number when question.AnswerType == AnswerType.WholeNumber:
                if (decimal.Truncate(number.Value) != number.Value)
                {
                    yield return Block(PolicyRuleCodes.AnswerValueInvalid, question.Code);
                }

                break;
            case NumberValue number:
                if (number.Value < 0m)
                {
                    yield return Block(PolicyRuleCodes.AnswerValueInvalid, question.Code);
                }

                break;
            case DateRangeValue range:
                if (range.From >= range.To)
                {
                    yield return Block(PolicyRuleCodes.AnswerValueInvalid, question.Code);
                }

                break;
            case PartyReferenceValue reference:
                if (policy.FindParty(reference.PartyId) is null)
                {
                    yield return Block(PolicyRuleCodes.AnswerPartyUnknown, question.Code);
                }

                break;
            case PartyListValue list:
                // An empty list is an answer, not a gap: "no other household member drives the vehicle" is a
                // fact about the risk, and a question that needs at least one party enforces that where the
                // parties are (the travellers of a trip are required by the object, not by the answer).
                foreach (Guid partyId in list.PartyIds.Where(partyId => policy.FindParty(partyId) is null))
                {
                    yield return Block(PolicyRuleCodes.AnswerPartyUnknown, question.Code);
                }

                break;
            case TextListValue list:
                if (list.Values.Count == 0 || list.Values.Any(code => !IsCountry(code)))
                {
                    yield return Block(PolicyRuleCodes.AnswerValueInvalid, question.Code);
                }

                break;
        }
    }

    /// <summary>Whether the answer is a value of the type the question publishes.</summary>
    private static bool HasExpectedType(UnderwritingValue value, AnswerType answerType) => answerType switch
    {
        AnswerType.YesNo => value is BooleanValue,
        AnswerType.Choice => value is TextValue,
        AnswerType.WholeNumber => value is NumberValue,
        AnswerType.Money => value is NumberValue,
        AnswerType.Date => value is DateValue,
        AnswerType.DateRange => value is DateRangeValue,
        AnswerType.Country => value is TextValue,
        AnswerType.CountryList => value is TextListValue,
        AnswerType.PartyReference => value is PartyReferenceValue,
        AnswerType.PartyList => value is PartyListValue,
        AnswerType.Text => value is TextValue,
        _ => false,
    };

    /// <summary>Whether the policy carries the coverage the answer requires, on the subject it names.</summary>
    private static bool Carries(Policy policy, string? coverageCode, Guid? objectId)
    {
        if (IsBlank(coverageCode))
        {
            return true;
        }

        return policy.ActiveCoverages.Any(coverage =>
            string.Equals(coverage.Code, coverageCode, StringComparison.Ordinal)
            && (objectId is null || coverage.ObjectId == objectId));
    }

    /// <summary>
    /// The finding with the reason the catalog gives it: the document records the reason of a referral by
    /// its code, so the code of the finding is the reason, and the generic code is the fallback of a
    /// catalog that supplies none.
    /// </summary>
    private static PolicyIssue WithReason(QuestionEffect effect, PolicyIssue issue) =>
        effect.Reason is { } reason ? issue with { Code = reason } : issue;

    private static bool IsCountry(string? value) => value is { Length: 2 } && value.All(char.IsAsciiLetterUpper);
}
