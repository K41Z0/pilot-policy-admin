using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// The aggregates the registry answers for a query: how many policies of each status, and the premium the
/// registry carries (docs/phase2-domain.md §5).
/// </summary>
/// <remarks>
/// <para>
/// Every number here is computed from the policies and never stored as a mutable total. That is what makes
/// a cancelled policy harmless: it leaves the premium in force, and the premium it was written for and then
/// refunded stays visible in the written and the refunded figures instead of disappearing from a report.
/// </para>
/// <para>
/// The premium counts are over the transaction range of the query, while the status counts describe the
/// registry as it is on the day it is read: a policy does not stop existing because a report looks at last
/// month.
/// </para>
/// </remarks>
public sealed record PolicyRegistrySummary
{
    /// <summary>The number of policies the query matches, over every page.</summary>
    public required int Policies { get; init; }

    /// <summary>How many policies the registry holds per status.</summary>
    public required IReadOnlyDictionary<PolicyStatus, int> StatusCounts { get; init; }

    /// <summary>The premium the matching policies carry for their current versions, while in force.</summary>
    public required decimal InForcePremium { get; init; }

    /// <summary>The sum of the journal's changes over the transaction range.</summary>
    public required decimal WrittenPremium { get; init; }

    /// <summary>The part of the written premium a cancellation refunded, over the transaction range.</summary>
    public required decimal RefundedPremium { get; init; }

    /// <summary>The number of cancellations processed in the transaction range.</summary>
    public required int Cancellations { get; init; }

    /// <summary>The first transaction date the premium covers, where the query set one.</summary>
    public DateOnly? TransactionFrom { get; init; }

    /// <summary>The last transaction date the premium covers, where the query set one.</summary>
    public DateOnly? TransactionTo { get; init; }

    /// <summary>The day the readings were taken on.</summary>
    public required DateOnly AsOf { get; init; }
}
