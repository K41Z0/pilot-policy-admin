using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Takes a party out of the draft — a traveller who is no longer on the trip, an additional insured the
/// reader removed (ARCHITECTURE.md §4.7).
/// </summary>
/// <remarks>
/// A party the step no longer shows is a party the reader cannot edit, and a party left in the draft still
/// takes part in the rules and in the document. The removal therefore goes through the aggregate, which owns
/// the list of parties, rather than being implied by a change of the object that names the party. The moment
/// of the change comes from the clock, like every other write of the draft.
/// </remarks>
public sealed class RemoveParty
{
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="clock">The clock the moment of the change comes from.</param>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    public RemoveParty(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Removes the party from the draft.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="partyId">The identity of the party to remove.</param>
    /// <returns>Success, or the reason the draft cannot change or carries no such party.</returns>
    public Result Execute(Policy draft, Guid partyId)
    {
        ArgumentNullException.ThrowIfNull(draft);

        return draft.RemoveParty(partyId, _clock.Now);
    }
}
