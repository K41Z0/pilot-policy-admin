using System.Globalization;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// The stable codes with which the application refuses a request it cannot describe to the rating engine.
/// </summary>
/// <remarks>
/// They are <c>area.code</c> codes like the domain's, so the user interface maps them to a resource the
/// same way (ARCHITECTURE.md §4.14). A source the draft cannot supply is not a broken catalog and not a
/// broken policy: it is a draft that has not been filled in yet, and the wizard says which fact is missing.
/// </remarks>
public static class DraftRequestErrors
{
    /// <summary>A factor of the line reads a fact the draft does not carry, or carries as another type.</summary>
    public const string SourceUnresolved = "draft.source_unresolved";
}

/// <summary>
/// Turns a draft into the request the rating engine prices (docs/rating-model-v1.md §3).
/// </summary>
/// <remarks>
/// <para>
/// The engine never reads a policy: the request is the caller's account of it, and this class is that
/// account. Every selected coverage becomes one selection with its limit set, its deductible and the values
/// of the factors that price it; the objects come along for the exposure a basis counts from them.
/// </para>
/// <para>
/// The limit set key is not a member of the draft — a coverage records the limits it was given, which is
/// what the document publishes — so it is recovered from those limits by
/// <see cref="LimitSetMatcher"/>. The catalog publishes the set, the draft carries the resolved amounts, and
/// the key is the name the engine multiplies by.
/// </para>
/// </remarks>
internal static class DraftRatingRequest
{
    /// <summary>The request that describes the draft against the line, or the reason it cannot be built.</summary>
    /// <param name="draft">The draft with its selections and answers.</param>
    /// <param name="line">The catalog version of the draft.</param>
    internal static Result<RatingRequest> Create(Policy draft, LineDefinition line)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(line);

        if (draft.ActiveCoverages.Count == 0)
        {
            return Result.Failure<RatingRequest>(Error.Of(
                RatingErrors.CoverageRequiredMissing,
                $"The draft {draft.QuoteNumber} selects no coverage of {line.Code}."));
        }

        List<CoverageSelection> selections = [];
        foreach (Coverage coverage in draft.ActiveCoverages)
        {
            CoverageDefinition? definition = line.FindCoverage(coverage.Code);
            if (definition is null)
            {
                return Result.Failure<RatingRequest>(Error.Of(
                    RatingErrors.CoverageUnknown,
                    $"{coverage.Code} is not a coverage of {line.Code} version {line.CatalogVersion}."));
            }

            Result<IReadOnlyDictionary<string, FactorValue>> factors =
                FactorSourceValues.Resolve(draft, line, coverage.Code);
            if (factors.IsFailure)
            {
                return Result.Failure<RatingRequest>(factors.Error!);
            }

            string? limitSetKey = null;
            if (definition.LimitSets.Count > 0)
            {
                limitSetKey = LimitSetMatcher.Find(definition, coverage);
                if (limitSetKey is null)
                {
                    return Result.Failure<RatingRequest>(Error.Of(
                        RatingErrors.LimitUnknown,
                        $"The limits of {coverage.Code} are not one of the sets the catalog publishes."));
                }
            }

            selections.Add(new CoverageSelection
            {
                CoverageCode = coverage.Code,
                ObjectId = coverage.ObjectId,
                LimitSetKey = limitSetKey,
                Deductible = coverage.Deductibles.Count > 0 ? coverage.Deductibles[0] : null,
                Limits = coverage.Limits,
                FactorValues = factors.Value,
            });
        }

        return Result.Success(new RatingRequest
        {
            LobCode = draft.LobCode,
            CatalogVersion = draft.CatalogVersion,
            Coverages = selections,
            Objects = draft.Objects,
        });
    }

    /// <summary>The age in whole years of a party on a day.</summary>
    /// <param name="party">The party.</param>
    /// <param name="on">The day the age is counted on.</param>
    internal static int AgeAt(Party party, DateOnly on)
    {
        ArgumentNullException.ThrowIfNull(party);

        return party.DateOfBirth is { } birth ? AgeInYears(birth, on) : 0;
    }

    /// <summary>The whole years between a day and a later day: the age of a person, of a vehicle, of a licence.</summary>
    /// <param name="from">The earlier day, for example a date of birth.</param>
    /// <param name="on">The day the years are counted on.</param>
    internal static int AgeInYears(DateOnly from, DateOnly on)
    {
        int years = on.Year - from.Year;
        return from > on.AddYears(-years) ? years - 1 : years;
    }

    /// <summary>The day an answer was given, or the quote date when it was not recorded.</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="draft">The draft the answer belongs to.</param>
    internal static DateOnly ReferenceDay(UnderwritingAnswer answer, Policy draft) =>
        answer.AnsweredAt is { } answeredAt ? DateOnly.FromDateTime(answeredAt.UtcDateTime) : draft.QuoteDate;

    /// <summary>A number as the catalog names it, invariant of culture.</summary>
    internal static string Key(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
