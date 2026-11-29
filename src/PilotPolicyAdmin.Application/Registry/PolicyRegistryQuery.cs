using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>The order of the registry rows (docs/phase2-domain.md §5).</summary>
public enum PolicyRegistryOrder
{
    /// <summary>By policy number, ascending: the default, and stable across pages.</summary>
    PolicyNumber = 0,

    /// <summary>By the first day of cover, newest first.</summary>
    EffectiveDate = 1,

    /// <summary>By the last transaction, newest first: what was touched most recently.</summary>
    LastTransaction = 2,

    /// <summary>By the moment of issue, newest first: the policies the registry took in last.</summary>
    IssuedAt = 3,
}

/// <summary>
/// What the registry is asked for: a filter, an order and a page (docs/phase2-domain.md §5, §12).
/// </summary>
/// <remarks>
/// <para>
/// The query is the whole contract of a list, so a filter the user interface offers is a member here and
/// not a method on the page: the mock reads every policy file in the browser and a backend translates this
/// value into a <c>WHERE</c> clause, and neither the use case nor the component changes.
/// </para>
/// <para>
/// The page is one-based and its size is bounded: an unbounded list is not a registry a person reads. The
/// transaction range filters the premium aggregates and the cancellations of the summary, not the rows —
/// a row describes the policy, not a period.
/// </para>
/// </remarks>
public sealed record PolicyRegistryQuery
{
    /// <summary>The largest page the registry answers.</summary>
    public const int MaximumPageSize = 100;

    /// <summary>Every policy the registry holds, first page.</summary>
    public static PolicyRegistryQuery All { get; } = new();

    /// <summary>The status a row must have, or <see langword="null"/> for every status.</summary>
    public PolicyStatus? Status { get; init; }

    /// <summary>The line a row must belong to, or <see langword="null"/> for every line.</summary>
    public string? LobCode { get; init; }

    /// <summary>Text the policy number or the name of the insured must contain, or <see langword="null"/>.</summary>
    public string? Text { get; init; }

    /// <summary>The first day of a term range: the policy must still be in force on it.</summary>
    public DateOnly? EffectiveFrom { get; init; }

    /// <summary>The last day of a term range: the policy must have started on or before it.</summary>
    public DateOnly? EffectiveTo { get; init; }

    /// <summary>The page, one-based.</summary>
    public int Page { get; init; } = 1;

    /// <summary>The number of rows on a page, at most <see cref="MaximumPageSize"/>.</summary>
    public int PageSize { get; init; } = 25;

    /// <summary>The order of the rows.</summary>
    public PolicyRegistryOrder Order { get; init; } = PolicyRegistryOrder.PolicyNumber;

    /// <summary>The first transaction date the premium aggregates cover, or <see langword="null"/> for the start.</summary>
    public DateOnly? TransactionFrom { get; init; }

    /// <summary>The last transaction date the premium aggregates cover, or <see langword="null"/> for the end.</summary>
    public DateOnly? TransactionTo { get; init; }

    /// <summary>The page the query asks for, at least the first.</summary>
    public int NormalizedPage => Math.Max(1, Page);

    /// <summary>The page size the query asks for, between one row and <see cref="MaximumPageSize"/>.</summary>
    public int NormalizedPageSize => Math.Clamp(PageSize, 1, MaximumPageSize);
}
