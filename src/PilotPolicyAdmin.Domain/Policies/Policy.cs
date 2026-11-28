namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>
/// The policy draft and its lifecycle (<c>quote</c>, <c>bound</c>, <c>issued</c>), with its parties,
/// insured objects, coverages and underwriting answers (ARCHITECTURE.md §1, §3.1).
/// </summary>
/// <remarks>
/// The type exists in the skeleton so that the layer registry has a stable anchor (ARCHITECTURE.md
/// §8.1); its state, statuses and rules belong to the policy slice that owns this file.
/// </remarks>
public sealed class Policy
{
}
