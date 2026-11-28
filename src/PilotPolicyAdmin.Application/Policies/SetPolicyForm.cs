using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Sets the policy form of a homeowners policy — HO-2, HO-3 or HO-5 — which decides the perils the line
/// covers (docs/policy-rules.md, the form rule).
/// </summary>
/// <remarks>
/// The form is a fact of the policy the insured bought, not something the line derives, so it is a choice
/// of the wizard and a value of the draft. A line that does not sell forms has none, and the policy rule
/// refuses a form on it.
/// </remarks>
public sealed class SetPolicyForm
{
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="clock">The clock the moment of the change comes from.</param>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    public SetPolicyForm(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Sets the form of the policy.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="form">The form.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result Execute(Policy draft, PolicyForm form)
    {
        ArgumentNullException.ThrowIfNull(draft);

        return draft.SetForm(form, _clock.Now);
    }
}
