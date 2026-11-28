using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Records the answer to an underwriting question of the draft, and drops the answers a change has hidden
/// (ARCHITECTURE.md §4.7).
/// </summary>
/// <remarks>
/// <para>
/// An answer records the version of the question it answered, because after a question changes the old
/// answer is no longer an answer to the new one. The answer's identity is the question and the subject it
/// is about; the wizard answers about the policy, so the subject is the draft itself.
/// </para>
/// <para>
/// A question that stops being asked keeps no answer: the answer would sit in the document without a
/// question to explain it, and the rating request would price a fact the reader no longer confirms. The
/// use case prunes those answers after every change, which is the same rule the wizard draws with
/// <see cref="QuestionVisibility"/>.
/// </para>
/// </remarks>
public sealed class AnswerQuestion
{
    private readonly ILineCatalog _catalog;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the question is read from.</param>
    /// <param name="clock">The clock the moment of the answer comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public AnswerQuestion(ILineCatalog catalog, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(clock);

        _catalog = catalog;
        _clock = clock;
    }

    /// <summary>Records an answer about the policy.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="questionCode">The code of the question in the catalog version of the draft.</param>
    /// <param name="value">The answer, in the type the question expects.</param>
    /// <returns>Success, or the first reason the answer is not an answer to that question.</returns>
    public Result Execute(Policy draft, string questionCode, UnderwritingValue value)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentException.ThrowIfNullOrWhiteSpace(questionCode);
        ArgumentNullException.ThrowIfNull(value);

        Result<LineDefinition> lineResult = DraftLine.Find(_catalog, draft);
        if (lineResult.IsFailure)
        {
            return Result.Failure(lineResult.Error!);
        }

        LineDefinition line = lineResult.Value;
        QuestionDefinition? question = line.FindQuestion(questionCode);
        if (question is null || !question.Active)
        {
            return Result.Failure(Error.Of(
                PolicyRuleCodes.QuestionUnknown,
                $"{questionCode} is not a question of {line.Code} version {line.CatalogVersion}."));
        }

        if (question.AnswerType == AnswerType.Choice
            && value is TextValue choice
            && !question.Options.Contains(choice.Value, StringComparer.Ordinal))
        {
            return Result.Failure(Error.Of(
                PolicyRuleCodes.AnswerOptionUnknown,
                $"{questionCode} does not offer {choice.Value}."));
        }

        Result saved = draft.SetAnswer(
            new UnderwritingAnswer
            {
                QuestionCode = question.Code,
                QuestionVersion = question.Version,
                Value = value,
                AnsweredAt = _clock.Now,
            },
            _clock.Now);

        return saved.IsFailure ? saved : PruneHidden(draft, line);
    }

    /// <summary>Removes the answers to the questions the draft no longer asks.</summary>
    private Result PruneHidden(Policy draft, LineDefinition line)
    {
        foreach (QuestionDefinition question in line.Questions)
        {
            if (question.ShowWhen is null || QuestionVisibility.IsShown(draft, question))
            {
                continue;
            }

            Result removed = draft.RemoveAnswer(question.Code, objectId: null, partyId: null, _clock.Now);
            if (removed.IsFailure)
            {
                return removed;
            }
        }

        return Result.Success();
    }
}
