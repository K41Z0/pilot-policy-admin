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

    /// <summary>How the matching policies are spread over the lines, by line code, in the order of the code.</summary>
    public required IReadOnlyList<PolicyRegistryLine> Lines { get; init; }

    /// <summary>The currency every amount of the summary is in.</summary>
    /// <remarks>
    /// A policy is in the currency of its line and the catalog publishes one currency for its lines, so a
    /// summary is read in one currency. A catalog of several currencies would make the sums below amounts of
    /// different things; that is a decision which changes this type, not a number to pick here.
    /// </remarks>
    public required string CurrencyCode { get; init; }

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

/// <summary>
/// What the registry answers about one line: the policies of that line and the premium they carry while in
/// force (docs/phase2-domain.md §5).
/// </summary>
/// <remarks>
/// The line is the unit a reader works a book of several lines by, and it is the only unit of the summary
/// whose currency is exact: every policy of a line is in the currency of that line.
/// </remarks>
public sealed record PolicyRegistryLine
{
    /// <summary>The line the policies belong to.</summary>
    public required string LobCode { get; init; }

    /// <summary>The number of policies of the line the query matches.</summary>
    public required int Policies { get; init; }

    /// <summary>The premium the policies of the line carry for their current versions, while in force.</summary>
    public required decimal InForcePremium { get; init; }
}
