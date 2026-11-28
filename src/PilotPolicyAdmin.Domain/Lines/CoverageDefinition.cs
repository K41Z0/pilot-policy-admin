using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>
/// A coverage the line offers: what it insures, how it is priced, and which limits and deductibles the
/// insured may choose (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// <paramref name="Mandatory"/> marks a coverage the line always requires. A choice between forms — the
/// auto liability either as bodily injury and property damage together or as one combined single limit —
/// is not a mandatory flag but a <see cref="CoverageRequirement"/> of the line.
/// </remarks>
public sealed record CoverageDefinition
{
    /// <summary>The code of the coverage, unique inside the line.</summary>
    public required string Code { get; init; }

    /// <summary>The name of the coverage in the language of the catalog.</summary>
    public required string Label { get; init; }

    /// <summary>The class of risk the coverage belongs to.</summary>
    public required CoverageCategory Category { get; init; }

    /// <summary>Whether the coverage insures one object or the policy as a whole.</summary>
    public required CoverageScope Scope { get; init; }

    /// <summary>What one unit of exposure is for this coverage.</summary>
    public required ExposureBasis Basis { get; init; }

    /// <summary>The published rate of the coverage.</summary>
    public required Rate Rate { get; init; }

    /// <summary>The limit options of the coverage, in catalog order.</summary>
    public IReadOnlyList<LimitSet> LimitSets { get; init; } = [];

    /// <summary>The deductible options of the coverage.</summary>
    public IReadOnlyList<DeductibleOption> Deductibles { get; init; } = [];

    /// <summary>Whether the line always requires this coverage.</summary>
    public bool Mandatory { get; init; }

    /// <summary>The limit option with the given key, or <see langword="null"/>.</summary>
    public LimitSet? FindLimitSet(string key) =>
        LimitSets.FirstOrDefault(set => string.Equals(set.Key, key, StringComparison.Ordinal));
}

/// <summary>
/// A choice a line offers between complete combinations of coverages
/// (docs/rating-model-v1.md §4, docs/policy-document.md §4).
/// </summary>
/// <remarks>
/// Exactly one alternative must be fully selected: the auto line offers
/// <c>[AUTO_LIAB_BI, AUTO_LIAB_PD]</c> or <c>[AUTO_LIAB_CSL</c>], never both, and this is catalog data
/// rather than a rule of the engine. An alternative of one code is a mutually exclusive choice; an
/// alternative of several codes is a combination that only makes sense together.
/// </remarks>
/// <param name="Code">The code of the requirement, for diagnostics and translations.</param>
/// <param name="Alternatives">The combinations, one of which must be fully selected.</param>
public sealed record CoverageRequirement(string Code, IReadOnlyList<IReadOnlyList<string>> Alternatives);
