using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// Which journal entries a search returns: one policy, one type, one line, a period, and how many
/// (docs/phase2-domain.md §8.3).
/// </summary>
/// <remarks>
/// The search exists for the views that read the journal without opening a policy — the last transactions of
/// the registry, the premium written in a period — so it filters on the transaction itself and never on the
/// policy it belongs to, except where the caller names one.
/// </remarks>
public sealed record PolicyTransactionQuery
{
    /// <summary>The largest number of entries a search returns.</summary>
    public const int MaximumCount = 200;

    /// <summary>Every entry of the registry, newest first.</summary>
    public static PolicyTransactionQuery All { get; } = new();

    /// <summary>The policy whose journal is searched, or <see langword="null"/> for every policy.</summary>
    public Guid? PolicyId { get; init; }

    /// <summary>The kind of entry, or <see langword="null"/> for every kind.</summary>
    public PolicyTransactionType? Type { get; init; }

    /// <summary>The line of the policy, or <see langword="null"/> for every line.</summary>
    public string? LobCode { get; init; }

    /// <summary>The first transaction date the search covers, or <see langword="null"/> for the start.</summary>
    public DateOnly? From { get; init; }

    /// <summary>The last transaction date the search covers, or <see langword="null"/> for the end.</summary>
    public DateOnly? To { get; init; }

    /// <summary>The number of entries the caller wants, at most <see cref="MaximumCount"/>.</summary>
    public int Count { get; init; } = 20;

    /// <summary>The number of entries the query asks for, between one and <see cref="MaximumCount"/>.</summary>
    public int NormalizedCount => Math.Clamp(Count, 1, MaximumCount);
}
