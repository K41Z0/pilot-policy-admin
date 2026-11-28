namespace PilotPolicyAdmin.Domain.Rating;

/// <summary>What an adjustment of the premium is (docs/policy-schema-v1.json, premium.adjustments[].kind).</summary>
public enum AdjustmentKind
{
    /// <summary>The line minimum raised the premium; the amount is the difference.</summary>
    Minimum = 0,

    /// <summary>A charge of the line, such as the policy issue fee.</summary>
    Fee = 1,
}

/// <summary>
/// One line of the premium that is not a coverage row: the minimum-premium supplement or a fee of the
/// line (docs/rating-model-v1.md §2, §3).
/// </summary>
/// <remarks>
/// The minimum is its own line rather than an edit of a row, so a total above the sum of the rows is
/// explainable and the document adds up for a reader. A fee carries the code and the label of the
/// catalog; the minimum carries the code <c>MIN_PREMIUM</c> and an engine label.
/// </remarks>
/// <param name="Code">The stable code of the adjustment, for a resource key of the user interface.</param>
/// <param name="Label">The label in the language of the catalog.</param>
/// <param name="Kind">Whether the line minimum or a fee.</param>
/// <param name="Amount">The amount in the currency of the policy.</param>
public sealed record Adjustment(string Code, string Label, AdjustmentKind Kind, decimal Amount);

/// <summary>
/// The premium as the engine computed it: one row per selected coverage, the adjustments, and the totals
/// that follow from them (docs/rating-model-v1.md §5).
/// </summary>
/// <remarks>
/// The snapshot is the only place a premium exists — the draft stores none, so a stale total cannot be
/// shown or exported (ARCHITECTURE.md §1.4). It is immutable, and <see cref="SnapshotId"/> is derived
/// from its content: the same catalog version and the same request produce the same identity, so a
/// re-rate is comparable and an export is diffable. Once bound, the policy keeps the snapshot it was
/// bound with and a later tariff does not rewrite it.
/// </remarks>
/// <param name="SnapshotId">The identity of the snapshot, derived from what it prices.</param>
/// <param name="EngineVersion">The version of the rating model that produced the numbers.</param>
/// <param name="Rows">The premium rows, in the catalog order of the coverages.</param>
/// <param name="Adjustments">The minimum-premium supplement and the fees of the line, in that order.</param>
/// <param name="Net">The sum of the rows and of the minimum-premium adjustment.</param>
/// <param name="Fees">The sum of the fees of the line.</param>
/// <param name="TaxRate">The tax rate of the line, applied once to the net and the fees.</param>
/// <param name="Tax">The rounded tax.</param>
/// <param name="Total">The net, the fees and the tax.</param>
/// <param name="MinimumPremiumApplied">Whether the line minimum raised the premium.</param>
public sealed record PremiumSnapshot(
    Guid SnapshotId,
    string EngineVersion,
    IReadOnlyList<PremiumRow> Rows,
    IReadOnlyList<Adjustment> Adjustments,
    decimal Net,
    decimal Fees,
    decimal TaxRate,
    decimal Tax,
    decimal Total,
    bool MinimumPremiumApplied);
