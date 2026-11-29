using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// A policy as opening it shows it: the aggregate, the reading of the day, the premium figures a reader
/// asks for, and the current version (docs/phase2-domain.md §5, §9.3).
/// </summary>
/// <remarks>
/// The readings are taken on a day the use case supplies from the clock, so a page shows the same numbers a
/// test pins with a fixed clock. They are derived from the aggregate and never stored: a policy that reads
/// differently tomorrow has not changed, the calendar has.
/// </remarks>
public sealed record OpenedPolicy
{
    /// <summary>The policy, its versions and its journal.</summary>
    public required PolicyAggregate Aggregate { get; init; }

    /// <summary>How the policy reads on the day it was opened.</summary>
    public required PolicyReading Reading { get; init; }

    /// <summary>The version the policy currently reads.</summary>
    public required PolicyVersion CurrentVersion { get; init; }

    /// <summary>The current version's premium while the policy is in force, otherwise zero.</summary>
    public required decimal InForcePremium { get; init; }

    /// <summary>The sum of the journal's changes.</summary>
    public required decimal WrittenPremium { get; init; }

    /// <summary>The premium not yet earned at the day the policy was opened; zero after cancellation or expiry.</summary>
    public required decimal UnearnedPremium { get; init; }

    /// <summary>The premium earned at the day the policy was opened.</summary>
    public required decimal EarnedPremium { get; init; }

    /// <summary>The day the readings were taken on.</summary>
    public required DateOnly AsOf { get; init; }

    /// <summary>
    /// Reads an aggregate as of a day.
    /// </summary>
    /// <param name="aggregate">The policy.</param>
    /// <param name="asOf">The day the readings are taken on.</param>
    /// <returns>The policy as opening it shows it.</returns>
    /// <exception cref="ArgumentNullException">The aggregate is null.</exception>
    public static OpenedPolicy From(PolicyAggregate aggregate, DateOnly asOf)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        return new OpenedPolicy
        {
            Aggregate = aggregate,
            Reading = aggregate.Read(asOf),
            CurrentVersion = aggregate.CurrentVersion,
            InForcePremium = aggregate.InForcePremium(asOf),
            WrittenPremium = aggregate.WrittenPremium,
            UnearnedPremium = aggregate.UnearnedPremium(asOf),
            EarnedPremium = aggregate.EarnedPremium(asOf),
            AsOf = asOf,
        };
    }
}

/// <summary>
/// The overview of the registry: a page of rows, the aggregates behind it and the last transactions
/// (docs/phase2-domain.md §5, §12).
/// </summary>
/// <remarks>
/// One use case answers the whole screen, because the page, the totals and the last transactions are three
/// readings of the same registry on the same day: a dashboard whose totals were read a moment after its
/// rows would be a dashboard a reader cannot add up.
/// </remarks>
public sealed record RegistryOverview
{
    /// <summary>The page of rows the query asked for.</summary>
    public required PolicyRegistryPage Page { get; init; }

    /// <summary>The aggregates of the same query.</summary>
    public required PolicyRegistrySummary Summary { get; init; }

    /// <summary>The last transactions of the registry, newest first.</summary>
    public required IReadOnlyList<PolicyTransaction> RecentTransactions { get; init; }

    /// <summary>The day the readings were taken on.</summary>
    public required DateOnly AsOf { get; init; }
}
