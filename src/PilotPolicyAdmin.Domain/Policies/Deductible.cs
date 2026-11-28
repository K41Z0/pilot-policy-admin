namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>How a deductible is counted (docs/policy-schema-v1.json, deductible.type).</summary>
public enum DeductibleType
{
    /// <summary>An amount of money the insured pays.</summary>
    Fixed = 0,

    /// <summary>A percentage of the loss the insured pays; 0 to 100.</summary>
    Percent = 1,

    /// <summary>A waiting period in whole days before the cover responds.</summary>
    WaitingDays = 2,
}

/// <summary>What a deductible is counted against (docs/policy-schema-v1.json, deductible.basis).</summary>
public enum DeductibleBasis
{
    /// <summary>Each claim carries the deductible.</summary>
    PerClaim = 0,

    /// <summary>Each event carries the deductible, whatever the number of claims.</summary>
    PerEvent = 1,
}

/// <summary>
/// One deductible of a coverage (docs/policy-document.md §2, coverages).
/// </summary>
/// <remarks>
/// A deductible in a <paramref name="Group"/> is chosen once for the whole policy: the homeowners base
/// deductible of coverage A applies to B, C and D unchanged, so every coverage that offers the group
/// carries the same option. <see cref="Amount"/> means money for <see cref="DeductibleType.Fixed"/>,
/// percent for <see cref="DeductibleType.Percent"/> and whole days for
/// <see cref="DeductibleType.WaitingDays"/>.
/// </remarks>
/// <param name="Type">How the deductible is counted.</param>
/// <param name="Amount">The amount of the deductible, in the unit of its type.</param>
/// <param name="Basis">What the deductible is counted against.</param>
/// <param name="Group">The shared group of the deductible, if it belongs to one.</param>
public sealed record Deductible(DeductibleType Type, decimal Amount, DeductibleBasis Basis, string? Group = null);
