using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Recovers the key of the limit set a coverage was selected with (docs/rating-model-v1.md §2).
/// </summary>
/// <remarks>
/// A draft records the limits it was given, not the name of the set they came from: the set is catalog data
/// and the amounts are the policy's. The catalog publishes each set as a list of entries with a scope, an
/// amount, and — for a derived or an object-supplied limit — the fact that the amount is not the catalog's.
/// A set matches when its entries and the coverage's limits agree on every scope, on the amount the catalog
/// publishes, and on the derivation where there is one; the pilot catalogs are then unambiguous, which a
/// test of every set of every line holds. The wizard asks the same question to show the chosen option, so the
/// matching is public rather than a detail of the request.
/// </remarks>
public static class LimitSetMatcher
{
    /// <summary>The key of the set the coverage's limits came from, or <see langword="null"/>.</summary>
    /// <param name="definition">The coverage definition of the catalog.</param>
    /// <param name="coverage">The coverage of the draft.</param>
    public static string? Find(CoverageDefinition definition, Coverage coverage)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(coverage);

        foreach (LimitSet set in definition.LimitSets)
        {
            if (Matches(set, coverage))
            {
                return set.Key;
            }
        }

        return null;
    }

    /// <summary>Whether the limits of the coverage are the limits of the set.</summary>
    private static bool Matches(LimitSet set, Coverage coverage)
    {
        if (set.Limits.Count != coverage.Limits.Count)
        {
            return false;
        }

        foreach (LimitEntry entry in set.Limits)
        {
            Limit? limit = coverage.Limits.FirstOrDefault(candidate => candidate.Scope == entry.Scope);
            if (limit is null)
            {
                return false;
            }

            if (entry.DerivedFrom is { } derivation)
            {
                if (limit.DerivedFrom is not { } actual
                    || !string.Equals(actual.CoverageCode, derivation.CoverageCode, StringComparison.Ordinal)
                    || actual.Percent != derivation.Percent)
                {
                    return false;
                }

                continue;
            }

            if (entry.Scope == LimitScope.SumInsured)
            {
                // The catalog publishes zero and the object supplies the value: the scope is the whole fact.
                continue;
            }

            if (limit.Amount != entry.Amount)
            {
                return false;
            }
        }

        return true;
    }
}
