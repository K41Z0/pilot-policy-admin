namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>
/// The lifecycle position of a policy: a quote, a bound policy, an issued policy
/// (docs/policy-document.md §3).
/// </summary>
/// <remarks>
/// The values are ordered, and the order is the rule: a policy only moves forward, and a rule declared
/// for a status applies from that status onward.
/// </remarks>
public enum PolicyStatus
{
    /// <summary>The draft is being prepared; nothing is committed yet.</summary>
    Quote = 0,

    /// <summary>The premium is frozen and the policy number is assigned; the draft no longer changes.</summary>
    Bound = 1,

    /// <summary>The policy document has been issued.</summary>
    Issued = 2,

    /// <summary>
    /// The cover was ended by a cancellation (docs/phase2-domain.md §4.1). The policy stays in the
    /// registry, read-only, with its versions and its journal; the value is terminal.
    /// </summary>
    Cancelled = 3,
}
