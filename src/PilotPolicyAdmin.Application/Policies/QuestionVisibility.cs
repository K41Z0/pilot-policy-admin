using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Whether a question of the line is asked of the draft (docs/policy-document.md §2, underwriting).
/// </summary>
/// <remarks>
/// A follow-up question is shown while the answers it depends on name one of its keys — the commute
/// distance is asked only when the vehicle is used to drive to work. The wizard draws the question and the
/// validator requires the answer, so both ask this one rule rather than each keeping a copy of it.
/// </remarks>
public static class QuestionVisibility
{
    /// <summary>Whether the question is asked of the draft.</summary>
    /// <param name="draft">The draft with the answers given so far.</param>
    /// <param name="question">The question.</param>
    /// <returns><see langword="true"/> when the question is active and its condition is met.</returns>
    public static bool IsShown(Policy draft, QuestionDefinition question)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(question);

        if (!question.Active)
        {
            return false;
        }

        if (question.ShowWhen is not { } condition)
        {
            return true;
        }

        return draft.Answers
            .Where(answer => string.Equals(answer.QuestionCode, condition.QuestionCode, StringComparison.Ordinal))
            .Any(answer => condition.AnswerKeys.Any(key => answer.Value.Matches(key)));
    }

    /// <summary>The answers to the questions of the line that are asked, in catalog order.</summary>
    /// <param name="draft">The draft with the answers given so far.</param>
    /// <param name="line">The catalog version of the draft.</param>
    /// <returns>The questions of the line with their answers, where an answer exists.</returns>
    public static IReadOnlyList<(QuestionDefinition Question, UnderwritingAnswer? Answer)> Asked(Policy draft, LineDefinition line)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(line);

        List<(QuestionDefinition Question, UnderwritingAnswer? Answer)> asked = [];
        foreach (QuestionDefinition question in line.Questions)
        {
            if (!IsShown(draft, question))
            {
                continue;
            }

            UnderwritingAnswer? answer = draft.Answers.FirstOrDefault(candidate =>
                string.Equals(candidate.QuestionCode, question.Code, StringComparison.Ordinal));
            asked.Add((question, answer));
        }

        return asked;
    }
}
