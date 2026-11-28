using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Records a party of the draft — the named insured, a driver, a joint insured — in its roles
/// (ARCHITECTURE.md §4.7).
/// </summary>
/// <remarks>
/// The party is a value of the draft: the wizard replaces it on every save, and the identity it carries
/// is what makes the second save the same party. The moment of the change comes from the clock, so the
/// document's audit block is a record of the application's time rather than of a component's.
/// </remarks>
public sealed class SaveParty
{
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="clock">The clock the moment of the change comes from.</param>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    public SaveParty(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Saves the party in the draft, replacing the party with the same identity.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="party">The party and the roles it holds.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result Execute(Policy draft, Party party)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(party);

        return draft.SetParty(party, _clock.Now);
    }
}
