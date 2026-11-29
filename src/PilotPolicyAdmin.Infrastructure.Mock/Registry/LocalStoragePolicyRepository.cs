using Microsoft.JSInterop;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Infrastructure.Mock.Registry;

/// <summary>
/// The registry of the pilot: the policy files in the browser's <c>localStorage</c>, one entry per policy and
/// one entry naming the policies the store holds.
/// </summary>
/// <remarks>
/// <para>
/// One adapter for both ports, because they read and write one store: the registry and the journal are two
/// views of the same policy files, and a second class holding the same keys would be a second way to break
/// the rule that a version and its transaction are written together.
/// </para>
/// <para>
/// The adapter does nothing but read and write strings: the file is the unit of persistence, so there is
/// nothing to serialize here and no rule to apply beyond the ones the store owns — a number that is already
/// in the registry and history that a write would drop are refused, because that is a fact of the store and
/// not of one policy (<c>policy.number_duplicate</c>, <c>version.immutable</c>, <c>transaction.immutable</c>).
/// </para>
/// <para>
/// The reads are synchronous under the asynchronous contract of the ports: <c>localStorage</c> answers in the
/// same browser turn, so the adapter uses the in-process runtime of WebAssembly and returns a completed task.
/// A backend adapter would await a server instead, with the same signatures.
/// </para>
/// </remarks>
public sealed class LocalStoragePolicyRepository : IPolicyRepository, ITransactionRepository
{
    private const string IndexKey = "pilot-policy-admin.registry";
    private const string PolicyPrefix = "pilot-policy-admin.policy.";

    private readonly IJSInProcessRuntime _storage;
    private readonly ILineCatalog _catalog;

    /// <summary>Creates the adapter over the browser's storage.</summary>
    /// <param name="runtime">The JavaScript runtime of the WebAssembly host.</param>
    /// <param name="catalog">The catalog a stored policy is read and written against.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidOperationException">The runtime cannot call JavaScript synchronously.</exception>
    public LocalStoragePolicyRepository(IJSRuntime runtime, ILineCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(catalog);

        _storage = runtime as IJSInProcessRuntime ?? throw new InvalidOperationException(
            "The registry writes the localStorage of the browser, which the in-process runtime of WebAssembly "
            + "provides and a server-side host does not.");
        _catalog = catalog;
    }

    /// <inheritdoc />
    public ValueTask<Result<PolicyRegistryPage>> ListAsync(
        PolicyRegistryQuery query,
        DateOnly asOf,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        Result<List<PolicyAggregate>> all = ReadAll();
        if (all.IsFailure)
        {
            return Failed<PolicyRegistryPage>(all.Error!);
        }

        List<PolicyRegistryRow> rows = [.. Matching(all.Value, query)
            .Select(aggregate => Row(aggregate, asOf))];

        IEnumerable<PolicyRegistryRow> ordered = query.Order switch
        {
            PolicyRegistryOrder.EffectiveDate => rows
                .OrderByDescending(row => row.EffectiveDate)
                .ThenBy(row => row.PolicyNumber, StringComparer.Ordinal),
            PolicyRegistryOrder.LastTransaction => rows
                .OrderByDescending(row => row.LastTransactionDate ?? DateOnly.MinValue)
                .ThenBy(row => row.PolicyNumber, StringComparer.Ordinal),
            PolicyRegistryOrder.IssuedAt => rows
                .OrderByDescending(row => row.IssuedAt)
                .ThenBy(row => row.PolicyNumber, StringComparer.Ordinal),
            _ => rows.OrderBy(row => row.PolicyNumber, StringComparer.Ordinal),
        };

        return Completed(Result.Success(new PolicyRegistryPage
        {
            Rows = [.. ordered
                .Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
                .Take(query.NormalizedPageSize)],
            Page = query.NormalizedPage,
            PageSize = query.NormalizedPageSize,
            Total = rows.Count,
        }));
    }

    /// <inheritdoc />
    public ValueTask<Result<PolicyRegistrySummary>> SummarizeAsync(
        PolicyRegistryQuery query,
        DateOnly asOf,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        Result<List<PolicyAggregate>> all = ReadAll();
        if (all.IsFailure)
        {
            return Failed<PolicyRegistrySummary>(all.Error!);
        }

        List<PolicyAggregate> matching = Matching(all.Value, query);

        List<PolicyTransaction> inRange = [.. matching
            .SelectMany(aggregate => aggregate.Transactions)
            .Where(transaction => InRange(transaction.TransactionDate, query.TransactionFrom, query.TransactionTo))];

        Dictionary<PolicyStatus, int> statusCounts = [];
        foreach (PolicyAggregate aggregate in matching)
        {
            statusCounts[aggregate.Policy.Status] = statusCounts.GetValueOrDefault(aggregate.Policy.Status) + 1;
        }

        // The line is the unit a reader works a book of several lines by, and the only unit whose currency
        // is exact: every policy of a line is in the currency of that line (docs/phase2-domain.md §5).
        PolicyRegistryLine[] lines = [.. matching
            .GroupBy(aggregate => aggregate.Policy.LobCode, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new PolicyRegistryLine
            {
                LobCode = group.Key,
                Policies = group.Count(),
                InForcePremium = group.Sum(aggregate => aggregate.InForcePremium(asOf)),
            })];

        return Completed(Result.Success(new PolicyRegistrySummary
        {
            Policies = matching.Count,
            StatusCounts = statusCounts,
            Lines = lines,
            CurrencyCode = Currency(matching),
            InForcePremium = matching.Sum(aggregate => aggregate.InForcePremium(asOf)),
            WrittenPremium = inRange.Sum(transaction => transaction.PremiumChange),
            RefundedPremium = -inRange
                .Where(transaction => transaction.Type == PolicyTransactionType.Cancellation)
                .Sum(transaction => transaction.PremiumChange),
            Cancellations = inRange.Count(transaction => transaction.Type == PolicyTransactionType.Cancellation),
            TransactionFrom = query.TransactionFrom,
            TransactionTo = query.TransactionTo,
            AsOf = asOf,
        }));
    }

    /// <inheritdoc />
    public ValueTask<Result<PolicyAggregate>> OpenAsync(Guid policyId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (policyId == Guid.Empty)
        {
            return Failed<PolicyAggregate>(Error.Of(
                RegistryRuleCodes.NotFound,
                "A policy is opened by its identity, and the identity is empty."));
        }

        Result<PolicyAggregate> aggregate = Read(policyId);
        return Completed(aggregate);
    }

    /// <inheritdoc />
    public ValueTask<Result> AddAsync(PolicyAggregate aggregate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        cancellationToken.ThrowIfCancellationRequested();

        Result<List<Guid>> index = ReadIndex();
        if (index.IsFailure)
        {
            return Completed(Result.Failure(index.Error!));
        }

        if (index.Value.Contains(aggregate.Policy.PolicyId))
        {
            return Completed(Result.Failure(Error.Of(
                RegistryRuleCodes.NumberDuplicate,
                $"The registry already holds a policy {aggregate.Policy.PolicyId:D}.")));
        }

        Result<List<PolicyAggregate>> all = ReadAll();
        if (all.IsFailure)
        {
            return Completed(Result.Failure(all.Error!));
        }

        if (all.Value.Any(stored => string.Equals(
                stored.Policy.PolicyNumber,
                aggregate.Policy.PolicyNumber,
                StringComparison.Ordinal)))
        {
            return Completed(Result.Failure(Error.Of(
                RegistryRuleCodes.NumberDuplicate,
                $"The registry already holds the policy number {aggregate.Policy.PolicyNumber}.")));
        }

        Result written = Write(aggregate);
        if (written.IsFailure)
        {
            return Completed(written);
        }

        index.Value.Add(aggregate.Policy.PolicyId);
        return Completed(WriteIndex(index.Value));
    }

    /// <inheritdoc />
    public ValueTask<Result> SaveAsync(PolicyAggregate aggregate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        cancellationToken.ThrowIfCancellationRequested();

        Result<PolicyAggregate> stored = Read(aggregate.Policy.PolicyId);
        if (stored.IsFailure)
        {
            return Completed(Result.Failure(Error.Of(
                RegistryRuleCodes.NotFound,
                $"The registry holds no policy {aggregate.Policy.PolicyId:D} to write.")));
        }

        Result kept = CheckKept(stored.Value, aggregate);
        return Completed(kept.IsFailure ? kept : Write(aggregate));
    }

    /// <inheritdoc />
    public ValueTask<Result<bool>> ContainsPolicyNumberAsync(
        string policyNumber,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyNumber);
        cancellationToken.ThrowIfCancellationRequested();

        Result<List<PolicyAggregate>> all = ReadAll();
        return Completed(all.IsFailure
            ? Result.Failure<bool>(all.Error!)
            : Result.Success(all.Value.Any(stored => string.Equals(
                stored.Policy.PolicyNumber,
                policyNumber,
                StringComparison.Ordinal))));
    }

    /// <inheritdoc />
    public ValueTask<Result<IReadOnlyList<PolicyTransaction>>> ReadJournalAsync(
        Guid policyId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Result<PolicyAggregate> aggregate = Read(policyId);
        return Completed(aggregate.IsFailure
            ? Result.Failure<IReadOnlyList<PolicyTransaction>>(aggregate.Error!)
            : Result.Success(aggregate.Value.Transactions));
    }

    /// <inheritdoc />
    public ValueTask<Result<IReadOnlyList<PolicyTransaction>>> SearchAsync(
        PolicyTransactionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        Result<List<PolicyAggregate>> all = ReadAll();
        if (all.IsFailure)
        {
            return Failed<IReadOnlyList<PolicyTransaction>>(all.Error!);
        }

        IEnumerable<(PolicyAggregate Policy, PolicyTransaction Transaction)> entries = all.Value
            .Where(policy => query.PolicyId is not { } policyId || policy.Policy.PolicyId == policyId)
            .Where(policy => query.LobCode is not { } lob
                || string.Equals(policy.Policy.LobCode, lob, StringComparison.Ordinal))
            .SelectMany(policy => policy.Transactions.Select(transaction => (Policy: policy, Transaction: transaction)))
            .Where(entry => query.Type is not { } type || entry.Transaction.Type == type)
            .Where(entry => InRange(entry.Transaction.TransactionDate, query.From, query.To));

        PolicyTransaction[] newestFirst = [.. entries
            .OrderByDescending(entry => entry.Transaction.TransactionDate)
            .ThenByDescending(entry => entry.Transaction.Sequence)
            .Take(query.NormalizedCount)
            .Select(entry => entry.Transaction)];

        return Completed(Result.Success<IReadOnlyList<PolicyTransaction>>(newestFirst));
    }

    /// <summary>The aggregates the query matches, over every page.</summary>
    private static List<PolicyAggregate> Matching(IReadOnlyList<PolicyAggregate> aggregates, PolicyRegistryQuery query)
    {
        IEnumerable<PolicyAggregate> matching = aggregates;

        if (query.Status is { } status)
        {
            matching = matching.Where(aggregate => aggregate.Policy.Status == status);
        }

        if (query.LobCode is { } lob)
        {
            matching = matching.Where(aggregate => string.Equals(aggregate.Policy.LobCode, lob, StringComparison.Ordinal));
        }

        if (query.EffectiveFrom is { } from)
        {
            matching = matching.Where(aggregate => aggregate.Policy.Term.ExpirationDate > from);
        }

        if (query.EffectiveTo is { } to)
        {
            matching = matching.Where(aggregate => aggregate.Policy.Term.EffectiveDate <= to);
        }

        if (query.Text is { } text)
        {
            matching = matching.Where(aggregate =>
                aggregate.Policy.PolicyNumber.Contains(text, StringComparison.OrdinalIgnoreCase)
                || NamedInsured(aggregate)?.Contains(text, StringComparison.OrdinalIgnoreCase) == true);
        }

        return [.. matching];
    }

    /// <summary>The row the list shows for a policy.</summary>
    private static PolicyRegistryRow Row(PolicyAggregate aggregate, DateOnly asOf) => new()
    {
        PolicyId = aggregate.Policy.PolicyId,
        PolicyNumber = aggregate.Policy.PolicyNumber,
        InsuredName = NamedInsured(aggregate),
        LobCode = aggregate.Policy.LobCode,
        CurrencyCode = aggregate.Policy.CurrencyCode,
        Status = aggregate.Policy.Status,
        Reading = aggregate.Read(asOf),
        EffectiveDate = aggregate.Policy.Term.EffectiveDate,
        IssuedAt = aggregate.Policy.IssuedAt,
        ExpirationDate = aggregate.Policy.Term.ExpirationDate,
        CancellationEffectiveDate = aggregate.Policy.Cancellation?.EffectiveDate,
        CurrentVersionNumber = aggregate.Policy.CurrentVersionNumber,
        VersionPremium = aggregate.CurrentVersion.VersionPremium,
        InForcePremium = aggregate.InForcePremium(asOf),
        WrittenPremium = aggregate.WrittenPremium,
        RefundedPremium = aggregate.RefundedPremium,
        LastTransactionDate = aggregate.LastTransactionDate,
    };

    /// <summary>The name of the named insured of the current version.</summary>
    private static string? NamedInsured(PolicyAggregate aggregate) =>
        aggregate.CurrentVersion.Content.Parties
            .FirstOrDefault(party => party.Roles.HasFlag(PartyRoles.NamedInsured))
            is { } insured
            ? insured.LegalName ?? insured.FullName
            : null;

    /// <summary>Whether a day falls inside a range where the range names it.</summary>
    private static bool InRange(DateOnly day, DateOnly? from, DateOnly? to) =>
        (from is not { } start || day >= start) && (to is not { } end || day <= end);

    /// <summary>The currency every amount of an answer is in.</summary>
    /// <param name="matching">The policies the answer is about.</param>
    /// <remarks>
    /// A summary is read in one currency, because a sum of two is not a sum: the amounts follow the policies
    /// the query matches, and the catalog for an empty registry, since a policy is in the currency of its
    /// line. A catalog of several currencies is a decision that changes the summary, not a number to pick
    /// here, so the first answer that finds more than one says so instead of adding them up.
    /// </remarks>
    private string Currency(List<PolicyAggregate> matching)
    {
        string[] currencies = [.. (matching.Count > 0
                ? matching.Select(aggregate => aggregate.Policy.CurrencyCode)
                : _catalog.Lines.Select(line => line.Currency))
            .Distinct(StringComparer.Ordinal)];

        return currencies.Length == 1
            ? currencies[0]
            : throw new InvalidOperationException(
                $"The registry is in {currencies.Length} currencies ({string.Join(", ", currencies)}); a summary is read in one.");
    }

    /// <summary>Whether the given aggregate only adds to what the store holds.</summary>
    private static Result CheckKept(PolicyAggregate stored, PolicyAggregate given)
    {
        if (given.Versions.Count < stored.Versions.Count
            || !stored.Versions.Select(version => version.VersionId).SequenceEqual(
                given.Versions.Take(stored.Versions.Count).Select(version => version.VersionId)))
        {
            return Result.Failure(Error.Of(
                RegistryRuleCodes.VersionImmutable,
                "A stored version is never replaced or removed."));
        }

        if (given.Transactions.Count < stored.Transactions.Count
            || !stored.Transactions.Select(transaction => transaction.TransactionId).SequenceEqual(
                given.Transactions.Take(stored.Transactions.Count).Select(transaction => transaction.TransactionId)))
        {
            return Result.Failure(Error.Of(
                RegistryRuleCodes.TransactionImmutable,
                "A stored journal entry is never replaced or removed."));
        }

        return Result.Success();
    }

    /// <summary>The aggregate of a policy the store holds, or a failure of the store.</summary>
    private Result<PolicyAggregate> Read(Guid policyId)
    {
        string? json;
        try
        {
            json = _storage.Invoke<string?>("localStorage.getItem", PolicyKey(policyId));
        }
        catch (JSException exception)
        {
            return Unavailable<PolicyAggregate>(exception);
        }

        if (json is null)
        {
            return Result.Failure<PolicyAggregate>(Error.Of(
                RegistryRuleCodes.NotFound,
                $"The registry holds no policy {policyId:D}."));
        }

        Result<PolicyFileDocument> parsed = PolicyFileDocumentJson.Deserialize(json);
        if (parsed.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(parsed.Error!);
        }

        return Line(parsed.Value.Policy.LobCode, parsed.Value.Policy.CatalogVersion) is { } line
            ? PolicyFileDocumentReader.Read(parsed.Value, line)
            : Result.Failure<PolicyAggregate>(Error.Of(
                RegistryRuleCodes.CatalogUnknown,
                $"No catalog version {parsed.Value.Policy.CatalogVersion} of {parsed.Value.Policy.LobCode} is registered."));
    }

    /// <summary>Every aggregate the store holds.</summary>
    private Result<List<PolicyAggregate>> ReadAll()
    {
        Result<List<Guid>> index = ReadIndex();
        if (index.IsFailure)
        {
            return Result.Failure<List<PolicyAggregate>>(index.Error!);
        }

        List<PolicyAggregate> aggregates = [];
        foreach (Guid policyId in index.Value)
        {
            Result<PolicyAggregate> aggregate = Read(policyId);
            if (aggregate.IsFailure)
            {
                return Result.Failure<List<PolicyAggregate>>(aggregate.Error!);
            }

            aggregates.Add(aggregate.Value);
        }

        return Result.Success(aggregates);
    }

    /// <summary>The identities of the policies the store holds.</summary>
    private Result<List<Guid>> ReadIndex()
    {
        string? value;
        try
        {
            value = _storage.Invoke<string?>("localStorage.getItem", IndexKey);
        }
        catch (JSException exception)
        {
            return Unavailable<List<Guid>>(exception);
        }

        List<Guid> ids = [];
        if (value is null)
        {
            return Result.Success(ids);
        }

        foreach (string id in value.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Guid.TryParse(id, out Guid policyId))
            {
                return Result.Failure<List<Guid>>(Error.Of(
                    RegistryRuleCodes.StorageUnavailable,
                    "The index of the registry holds a value that is not a policy identity."));
            }

            ids.Add(policyId);
        }

        return Result.Success(ids);
    }

    /// <summary>Writes the policy file of an aggregate.</summary>
    private Result Write(PolicyAggregate aggregate)
    {
        if (Line(aggregate.Policy.LobCode, aggregate.Policy.CatalogVersion) is not { } line)
        {
            return Result.Failure(Error.Of(
                RegistryRuleCodes.CatalogUnknown,
                $"No catalog version {aggregate.Policy.CatalogVersion} of {aggregate.Policy.LobCode} is registered."));
        }

        string json = PolicyFileDocumentJson.Serialize(PolicyFileDocumentBuilder.Build(aggregate, line));
        try
        {
            _storage.InvokeVoid("localStorage.setItem", PolicyKey(aggregate.Policy.PolicyId), json);
            return Result.Success();
        }
        catch (JSException exception)
        {
            return Result.Failure(Unavailable(exception));
        }
    }

    /// <summary>Writes the identities of the policies the store holds.</summary>
    private Result WriteIndex(IReadOnlyList<Guid> policyIds)
    {
        try
        {
            _storage.InvokeVoid("localStorage.setItem", IndexKey, string.Join('\n', policyIds.Select(id => id.ToString("D"))));
            return Result.Success();
        }
        catch (JSException exception)
        {
            return Result.Failure(Unavailable(exception));
        }
    }

    /// <summary>The catalog version a stored policy is read and written against.</summary>
    private LineDefinition? Line(string lobCode, int catalogVersion) =>
        _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, lobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == catalogVersion);

    /// <summary>The storage key of a policy file.</summary>
    private static string PolicyKey(Guid policyId) => PolicyPrefix + policyId.ToString("D");

    /// <summary>The failure of a storage the browser refused.</summary>
    private static Error Unavailable(Exception exception) =>
        Error.Of(RegistryRuleCodes.StorageUnavailable, exception.Message);

    /// <summary>The failure of a storage the browser refused, as a result of a value.</summary>
    private static Result<T> Unavailable<T>(Exception exception) => Result.Failure<T>(Unavailable(exception));

    /// <summary>A completed read that produced no value.</summary>
    private static ValueTask<Result<T>> Failed<T>(Error error) =>
        ValueTask.FromResult(Result.Failure<T>(error));

    /// <summary>A completed read.</summary>
    private static ValueTask<Result<T>> Completed<T>(Result<T> result) => ValueTask.FromResult(result);

    /// <summary>A completed write.</summary>
    private static ValueTask<Result> Completed(Result result) => ValueTask.FromResult(result);
}
