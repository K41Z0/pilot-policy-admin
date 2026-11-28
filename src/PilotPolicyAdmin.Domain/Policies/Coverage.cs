namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>The class of risk a coverage belongs to (docs/policy-schema-v1.json, coverage.category).</summary>
public enum CoverageCategory
{
    /// <summary>Liability towards third parties.</summary>
    Liability = 0,

    /// <summary>Damage to the insured's own property.</summary>
    Property = 1,

    /// <summary>Medical costs of persons.</summary>
    Medical = 2,

    /// <summary>A financial loss such as a cancelled trip.</summary>
    Financial = 3,

    /// <summary>A service benefit such as assistance.</summary>
    Assistance = 4,
}

/// <summary>What a coverage is attached to (docs/policy-schema-v1.json, coverage.appliesTo).</summary>
public enum CoverageScope
{
    /// <summary>The coverage insures one object of the policy.</summary>
    PerObject = 0,

    /// <summary>The coverage insures the policy as a whole, for example personal liability.</summary>
    PerPolicy = 1,
}

/// <summary>The state of a selected coverage (docs/policy-document.md §2).</summary>
public enum CoverageStatus
{
    /// <summary>The coverage is part of the policy.</summary>
    Active = 0,

    /// <summary>
    /// The coverage was selected and taken out before bind. A coverage that was never selected is absent
    /// instead: the catalog already knows the offer, so a second record of "not chosen" would be a second
    /// truth.
    /// </summary>
    Removed = 1,
}

/// <summary>
/// A coverage selected for the policy, with the limits and deductibles chosen for it
/// (docs/policy-document.md §2, coverages).
/// </summary>
/// <remarks>
/// The coverage repeats the category and the scope of its catalog definition so an exported policy is
/// readable without the catalog; the validator checks that the copy and the catalog agree. The premium is
/// not here: it is derived by the rating engine and never stored on the draft (ARCHITECTURE.md §1.4).
/// </remarks>
public sealed record Coverage
{
    /// <summary>The stable identity of the coverage inside the policy.</summary>
    public required Guid CoverageId { get; init; }

    /// <summary>The code of the coverage in the catalog version of the policy.</summary>
    public required string Code { get; init; }

    /// <summary>The name of the coverage at the moment it was selected, in the language of the catalog.</summary>
    public string? NameSnapshot { get; init; }

    /// <summary>The risk class of the coverage, as the catalog declares it.</summary>
    public required CoverageCategory Category { get; init; }

    /// <summary>Whether the coverage insures one object or the policy as a whole.</summary>
    public required CoverageScope Scope { get; init; }

    /// <summary>The insured object, for a coverage of scope <see cref="CoverageScope.PerObject"/>.</summary>
    public Guid? ObjectId { get; init; }

    /// <summary>Whether the coverage is active or was taken out before bind.</summary>
    public CoverageStatus Status { get; init; } = CoverageStatus.Active;

    /// <summary>The moment the coverage was selected.</summary>
    public DateTimeOffset? SelectedAt { get; init; }

    /// <summary>The limits of the coverage; at least one for an active coverage.</summary>
    public IReadOnlyList<Limit> Limits { get; init; } = [];

    /// <summary>The deductibles of the coverage; none where the coverage declares none.</summary>
    public IReadOnlyList<Deductible> Deductibles { get; init; } = [];
}
