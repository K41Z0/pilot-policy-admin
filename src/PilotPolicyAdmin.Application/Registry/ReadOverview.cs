using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// Reads the overview of the registry: the page, the aggregates and the last transactions, all as of the
/// same day (docs/phase2-domain.md §5, §12).
/// </summary>
/// <remarks>
/// One use case for the screen, because a dashboard whose totals were read a moment after its rows is a
/// dashboard a reader cannot add up. The day of the readings is the clock's, so a test pins the numbers a
/// page shows.
/// </remarks>
public sealed class ReadOverview
{
    private readonly IPolicyRepository _repository;
    private readonly ITransactionRepository _journal;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="repository">The registry the rows and the aggregates are read from.</param>
    /// <param name="journal">The journal the last transactions are read from.</param>
    /// <param name="clock">The clock the day of the readings comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public ReadOverview(IPolicyRepository repository, ITransactionRepository journal, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentNullException.ThrowIfNull(clock);

        _repository = repository;
        _journal = journal;
        _clock = clock;
    }

    /// <summary>Reads the overview.</summary>
    /// <param name="query">The filter, the order, the page and the transaction range.</param>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>The overview, or the reason the registry could not be read.</returns>
    /// <exception cref="ArgumentNullException">The query is null.</exception>
    public async ValueTask<Result<RegistryOverview>> ExecuteAsync(
        PolicyRegistryQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        DateOnly asOf = _clock.Today;

        Result<PolicyRegistryPage> page = await _repository.ListAsync(query, asOf, cancellationToken);
        if (page.IsFailure)
        {
            return Result.Failure<RegistryOverview>(page.Error!);
        }

        Result<PolicyRegistrySummary> summary = await _repository.SummarizeAsync(query, asOf, cancellationToken);
        if (summary.IsFailure)
        {
            return Result.Failure<RegistryOverview>(summary.Error!);
        }

        // The last transactions follow the line the overview is filtered on: a dashboard of the auto book
        // does not show a travel policy's journal.
        Result<IReadOnlyList<PolicyTransaction>> recent = await _journal.SearchAsync(
            new PolicyTransactionQuery { LobCode = query.LobCode, Count = RecentTransactions },
            cancellationToken);
        if (recent.IsFailure)
        {
            return Result.Failure<RegistryOverview>(recent.Error!);
        }

        return Result.Success(new RegistryOverview
        {
            Page = page.Value,
            Summary = summary.Value,
            RecentTransactions = recent.Value,
            AsOf = asOf,
        });
    }

    /// <summary>The number of last transactions the overview carries.</summary>
    private const int RecentTransactions = 10;
}
