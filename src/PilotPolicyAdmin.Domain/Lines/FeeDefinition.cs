namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>
/// A charge of the line that is added to the premium as its own adjustment line
/// (docs/rating-model-v1.md §2).
/// </summary>
/// <param name="Code">The code of the fee, for example <c>POLICY_FEE</c>.</param>
/// <param name="Label">The label of the fee in the language of the catalog.</param>
/// <param name="Amount">The amount of the fee in the currency of the line.</param>
/// <param name="Taxable">Whether the fee is included in the base the tax rate applies to.</param>
public sealed record FeeDefinition(string Code, string Label, decimal Amount, bool Taxable);
