using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>
/// A deductible a coverage offers, with the multiplier that prices it (docs/rating-model-v1.md §2).
/// </summary>
/// <remarks>
/// A higher deductible multiplies the premium below one, because the insured carries more of the loss. A
/// non-null <paramref name="Group"/> makes the option part of a policy-wide choice: every coverage that
/// offers the group carries the same option.
/// </remarks>
/// <param name="Group">The shared group of the option, if it belongs to one.</param>
/// <param name="Type">How the deductible is counted.</param>
/// <param name="Amount">The amount of the deductible, in the unit of its type.</param>
/// <param name="Basis">What the deductible is counted against.</param>
/// <param name="Multiplier">The multiplier the option applies to the rated base of the coverage.</param>
public sealed record DeductibleOption(
    string? Group,
    DeductibleType Type,
    decimal Amount,
    DeductibleBasis Basis,
    decimal Multiplier);
