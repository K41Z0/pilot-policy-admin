using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// One row of the registry: what the list shows about a policy without opening it
/// (docs/phase2-domain.md §5).
/// </summary>
/// <remarks>
/// The row is a projection of the aggregate, never a second truth: every amount on it is read from the
/// current version and the journal, and the reading — in force, not yet effective, ended, cancelled — is
/// computed for the day the registry is read on. A row never carries a premium the aggregate does not have,
/// and the insured's name comes from the named insured of the current version.
/// </remarks>
public sealed record PolicyRegistryRow
{
    /// <summary>The identity of the policy.</summary>
    public required Guid PolicyId { get; init; }

    /// <summary>The number assigned at issue.</summary>
    public required string PolicyNumber { get; init; }

    /// <summary>The name of the named insured of the current version.</summary>
    public string? InsuredName { get; init; }

    /// <summary>The line of the policy.</summary>
    public required string LobCode { get; init; }

    /// <summary>The currency the amounts of the row are in: the policy's, as issued.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>The lifecycle position: issued or cancelled.</summary>
    public required PolicyStatus Status { get; init; }

    /// <summary>How the policy reads on the day of the query: in force, not yet effective, ended, cancelled.</summary>
    public required PolicyReading Reading { get; init; }

    /// <summary>The first day of cover.</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The moment the policy was issued: when it entered the registry.</summary>
    public required DateTimeOffset IssuedAt { get; init; }

    /// <summary>The day after the last day of cover.</summary>
    public required DateOnly ExpirationDate { get; init; }

    /// <summary>The day cover ended, when the policy was cancelled.</summary>
    public DateOnly? CancellationEffectiveDate { get; init; }

    /// <summary>The highest version number written.</summary>
    public required int CurrentVersionNumber { get; init; }

    /// <summary>The premium of the current version for the days it prices.</summary>
    public required decimal VersionPremium { get; init; }

    /// <summary>The current version's premium while the policy is in force, otherwise zero.</summary>
    public required decimal InForcePremium { get; init; }

    /// <summary>The sum of the journal's changes: what the policy was written for, net of refunds.</summary>
    public required decimal WrittenPremium { get; init; }

    /// <summary>The part of the written premium a cancellation refunded.</summary>
    public required decimal RefundedPremium { get; init; }

    /// <summary>The last day a transaction was processed.</summary>
    public DateOnly? LastTransactionDate { get; init; }
}

/// <summary>One page of the registry, with the size of the whole answer.</summary>
public sealed record PolicyRegistryPage
{
    /// <summary>The rows of this page, in the order the query asked for.</summary>
    public required IReadOnlyList<PolicyRegistryRow> Rows { get; init; }

    /// <summary>The page, one-based.</summary>
    public required int Page { get; init; }

    /// <summary>The number of rows the page asks for.</summary>
    public required int PageSize { get; init; }

    /// <summary>The number of rows the query matches, over every page.</summary>
    public required int Total { get; init; }
}
