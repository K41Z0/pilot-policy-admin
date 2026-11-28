namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>How a limit applies to a loss (docs/policy-schema-v1.json, limit.scope).</summary>
public enum LimitScope
{
    /// <summary>The most paid for one injured person.</summary>
    PerPerson = 0,

    /// <summary>The most paid for all injuries in one accident; the second half of a split limit.</summary>
    PerAccident = 1,

    /// <summary>The most paid for one occurrence.</summary>
    PerOccurrence = 2,

    /// <summary>The most paid over the policy term.</summary>
    Aggregate = 3,

    /// <summary>The most paid per day of a covered event.</summary>
    PerDay = 4,

    /// <summary>The most paid for one scheduled item.</summary>
    PerItem = 5,

    /// <summary>
    /// The insured value of the object itself. The amount of such a limit is derived from the object,
    /// never entered: it equals the object's sum insured.
    /// </summary>
    SumInsured = 6,
}

/// <summary>
/// A limit expressed as a percentage of another coverage's limit (docs/policy-document.md §4): the
/// homeowners B, C and D limits are percentages of the dwelling limit A, and the rule is catalog data.
/// </summary>
/// <param name="CoverageCode">The coverage whose limit is the base of this one.</param>
/// <param name="Percent">The percentage of the base limit, greater than zero.</param>
public sealed record DerivedFrom(string CoverageCode, decimal Percent);

/// <summary>
/// One limit of a coverage (docs/policy-document.md §2, coverages).
/// </summary>
/// <remarks>
/// A split limit is two limits on one coverage — per person and per accident — not one range. The
/// <paramref name="Amount"/> is always the resolved amount of the document: for a limit whose value comes
/// from another coverage it is the derived amount, and <paramref name="DerivedFrom"/> records where it
/// came from. The policy resolves both kinds — <see cref="Policy.ResolveLimits"/> — so no reader has to.
/// </remarks>
/// <param name="Scope">How the limit applies to a loss.</param>
/// <param name="Amount">The amount in the currency of the policy.</param>
/// <param name="DerivedFrom">The derivation, for a limit that is a percentage of another coverage.</param>
public sealed record Limit(LimitScope Scope, decimal Amount, DerivedFrom? DerivedFrom = null);
