using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>
/// One limit inside a limit set (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// A split limit is two entries of one set, per person and per accident. An entry whose
/// <paramref name="DerivedFrom"/> is set takes its amount from another coverage: the catalog publishes the
/// percentage, and the policy resolves the money. An entry of scope
/// <see cref="LimitScope.SumInsured"/> takes its amount from the insured object, so its
/// <paramref name="Amount"/> is zero and the object supplies the value.
/// </remarks>
/// <param name="Scope">How the limit applies to a loss.</param>
/// <param name="Amount">The published amount, or zero for a limit the object or another coverage supplies.</param>
/// <param name="DerivedFrom">The derivation, for a limit that is a percentage of another coverage.</param>
public sealed record LimitEntry(LimitScope Scope, decimal Amount, DerivedFrom? DerivedFrom = null);

/// <summary>
/// A named combination of limits the insured chooses as one option, with the multiplier that prices it
/// (docs/rating-model-v1.md §2).
/// </summary>
/// <param name="Key">The key of the option, as the catalog and the document record it.</param>
/// <param name="Label">The label of the option in the language of the catalog.</param>
/// <param name="Limits">The limits of the option, in catalog order.</param>
/// <param name="Multiplier">The multiplier the option applies to the rated base of the coverage.</param>
public sealed record LimitSet(string Key, string Label, IReadOnlyList<LimitEntry> Limits, decimal Multiplier);
