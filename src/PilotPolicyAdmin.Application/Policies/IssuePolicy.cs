using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Issues the bound policy: the last transition of the pilot, after which the document is final
/// (docs/policy-document.md §3).
/// </summary>
/// <remarks>
/// Only a bound policy is issued, and not before it was bound. The moment is the clock's, so the document's
/// audit block runs forward with the transitions it records.
/// </remarks>
public sealed class IssuePolicy
{
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="clock">The clock the moment of the issue comes from.</param>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    public IssuePolicy(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Issues the policy.</summary>
    /// <param name="draft">The bound policy.</param>
    /// <returns>Success, or the reason the policy cannot be issued.</returns>
    public Result Execute(Policy draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        return draft.Issue(_clock.Now);
    }
}
