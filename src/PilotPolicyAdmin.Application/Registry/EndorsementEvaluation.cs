using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// A change evaluated against the policy it amends: the policy as it was, and the policy as it would be once
/// the change is written (ARCHITECTURE.md §10.3).
/// </summary>
/// <remarks>
/// The two states are the whole answer of an endorsement that is not yet stored: <see cref="Before"/> is the
/// version the change replaces and <see cref="After"/> holds the version that replaces it with its entry. A
/// preview shows their difference and writes neither.
/// </remarks>
internal sealed record EndorsementEvaluation
{
    /// <summary>The policy as it is stored.</summary>
    public required PolicyAggregate Before { get; init; }

    /// <summary>The policy with the next version and its transaction, not yet stored.</summary>
    public required PolicyAggregate After { get; init; }
}
