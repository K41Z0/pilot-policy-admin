using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Records the insured object of the draft, and the term a trip brings with it (ARCHITECTURE.md §4.7).
/// </summary>
/// <remarks>
/// A travel policy is the days of its trip: the object step is where those days are known, so the use case
/// sets the term from the trip rather than asking the reader for the same dates twice. The policy rules
/// still hold the rule — the cover must contain the trip — and report it if the term was changed later.
/// </remarks>
public sealed class SaveInsuredObject
{
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="clock">The clock the moment of the change comes from.</param>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    public SaveInsuredObject(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Saves the object in the draft, replacing the object with the same identity.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="insuredObject">The object with the details the line rates from.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result Execute(Policy draft, InsuredObject insuredObject)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(insuredObject);

        Result saved = draft.SetObject(insuredObject, _clock.Now);
        if (saved.IsFailure)
        {
            return saved;
        }

        if (insuredObject is Trip { StartDate: { } start, EndDate: { } end })
        {
            return draft.SetTerm(start, end.AddDays(1), _clock.Now);
        }

        return Result.Success();
    }
}
