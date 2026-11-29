using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Tests.Registry;

/// <summary>
/// A policy of the registry, built without the mock adapters: a small catalog of one line, the content it
/// prices, the draft that carries them, and the aggregate the store keeps (ARCHITECTURE.md §4.5 — the ports
/// of the application are proven sufficient by fakes of the test project).
/// </summary>
/// <remarks>
/// The catalog is the smallest one that satisfies the phase-1 rules: one liability coverage with two limit
/// sets, no questions, no factors, no fees. The ids and the days are constants, so a test can name the entity
/// it changes without searching for it.
/// </remarks>
internal static class RegistryFixture
{
    internal const string CoverageCode = "AUTO_LIAB_PD";

    internal const string TowingCode = "AUTO_TOWING";

    internal const string PolicyNumber = "AUTO-2026-000417";

    internal const string QuoteNumber = "Q-AUTO-2026-000417";

    internal static readonly Guid PolicyId = Guid.Parse("5d2f0b7a-3c14-4e88-9a61-0b8e2f4d7c19");

    internal static readonly Guid NamedInsuredId = Guid.Parse("8a3c1e5d-2b47-4f9a-8c60-1d5e9b3a7f24");

    internal static readonly Guid VehicleId = Guid.Parse("b6e9d2c4-7f13-4a58-9b07-2c4e8d1f6a35");

    internal static readonly Guid CoverageId = Guid.Parse("c7f0e3d5-8a24-4b69-ac18-3d5f9e2b7c46");

    internal static readonly Guid TowingCoverageId = Guid.Parse("d8a1f4e6-9b35-4c7a-bd29-4e6a0f3c8d57");

    internal static readonly Guid SecondDriverId = Guid.Parse("e9b2a5f7-0c46-4d8b-9e3a-5f7b1a4d9e68");

    internal static readonly DateOnly EffectiveDate = new(2027, 1, 1);

    internal static readonly DateOnly ExpirationDate = new(2028, 1, 1);

    internal static readonly DateTimeOffset QuotedAt = new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset BoundAt = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset IssuedAt = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset EndorsedAt = new(2027, 4, 1, 9, 0, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset CancelledAt = new(2027, 7, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The catalog version the policies of the tests are priced against.</summary>
    internal static LineDefinition Line() => new()
    {
        Code = "LOB_AUTO",
        Name = "Personal auto",
        SubjectType = InsuredObjectType.Vehicle,
        Currency = "EUR",
        CatalogVersion = 1,
        Coverages =
        [
            new CoverageDefinition
            {
                Code = CoverageCode,
                Label = "Property damage liability",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 100m),
                LimitSets =
                [
                    new LimitSet("PD_100", "100 000", [new LimitEntry(LimitScope.PerAccident, 100000m)], 1.0000m),
                    new LimitSet("PD_200", "200 000", [new LimitEntry(LimitScope.PerAccident, 200000m)], 1.5000m),
                ],
                Deductibles =
                [
                    new DeductibleOption(null, DeductibleType.Fixed, 250m, DeductibleBasis.PerClaim, 1.0000m),
                    new DeductibleOption(null, DeductibleType.Fixed, 500m, DeductibleBasis.PerClaim, 0.9500m),
                ],
            },
            new CoverageDefinition
            {
                Code = TowingCode,
                Label = "Towing and assistance",
                Category = CoverageCategory.Assistance,
                Scope = CoverageScope.PerObject,
                Basis = ExposureBasis.PerVehicleYear,
                Rate = new Rate(RateType.Flat, 50m),
                LimitSets =
                [
                    new LimitSet("TOW_100", "100", [new LimitEntry(LimitScope.PerAccident, 100m)], 1.0000m),
                ],
            },
        ],
    };

    /// <summary>The content of a policy of the test line: one named insured, one vehicle, one coverage.</summary>
    internal static PolicyContent Content(decimal limit = 100000m) => new()
    {
        Parties =
        [
            new Party
            {
                PartyId = NamedInsuredId,
                Type = PartyType.Individual,
                Roles = PartyRoles.NamedInsured | PartyRoles.Driver,
                FullName = "Anna Ozola",
                Identifier = "110585-12345",
                DateOfBirth = new DateOnly(1985, 5, 11),
                LicenseSince = new DateOnly(2004, 6, 1),
                Address = new Address("LV", "Riga", "Brīvības 1", "LV-1010"),
            },
        ],
        Objects =
        [
            new Vehicle
            {
                ObjectId = VehicleId,
                Vin = "WVWZZZ1JZXW000001",
                Make = "Volkswagen",
                Model = "Passat",
                Year = 2019,
                Usage = VehicleUsage.Commute,
            },
        ],
        Coverages =
        [
            new Coverage
            {
                CoverageId = CoverageId,
                Code = CoverageCode,
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                ObjectId = VehicleId,
                Status = CoverageStatus.Active,
                Limits = [new Limit(LimitScope.PerAccident, limit)],
            },
        ],
        Answers = [],
    };

    /// <summary>The draft of the test policy, moved to the issued status through the aggregate's own rules.</summary>
    internal static Policy Draft(LineDefinition line) => Build(line, Content(), issue: true);

    /// <summary>The draft of a policy of the test line with the given content, at the issued status.</summary>
    internal static Policy Draft(LineDefinition line, PolicyContent content) => Build(line, content, issue: true);

    /// <summary>The draft of the test policy, bound and not issued.</summary>
    internal static Policy DraftButBound(LineDefinition line) => Build(line, Content(), issue: false);

    private static Policy Build(LineDefinition line, PolicyContent content, bool issue)
    {
        Policy draft = Policy.Create(
            PolicyId,
            line.Code,
            line.CatalogVersion,
            QuoteNumber,
            DateOnly.FromDateTime(QuotedAt.UtcDateTime),
            EffectiveDate,
            ExpirationDate,
            "LV",
            line.Currency,
            QuotedAt).ShouldSucceed();

        if (content.PlanCode is { } plan)
        {
            draft.SetPlan(plan, BoundAt).ShouldSucceed();
        }

        foreach (Party party in content.Parties)
        {
            draft.SetParty(party, BoundAt).ShouldSucceed();
        }

        foreach (InsuredObject insuredObject in content.Objects)
        {
            draft.SetObject(insuredObject, BoundAt).ShouldSucceed();
        }

        foreach (Coverage coverage in content.Coverages)
        {
            draft.SetCoverage(coverage, BoundAt).ShouldSucceed();
        }

        foreach (UnderwritingAnswer answer in content.Answers)
        {
            draft.SetAnswer(answer, BoundAt).ShouldSucceed();
        }

        draft.Bind(line, PolicyNumber, BoundAt).ShouldSucceed();

        if (issue)
        {
            draft.Issue(IssuedAt).ShouldSucceed();
        }

        return draft;
    }

    /// <summary>A rating snapshot of the given total, as the fake rating service answers it.</summary>
    internal static PremiumSnapshot Snapshot(decimal total) => new(
        Guid.NewGuid(),
        "test",
        Rows: [],
        Adjustments: [],
        Net: total,
        Fees: 0m,
        TaxRate: 0m,
        Tax: 0m,
        Total: total,
        MinimumPremiumApplied: false);

    /// <summary>The aggregate of the test policy, as the store would hold it.</summary>
    internal static PolicyAggregate Aggregate(decimal total) => PolicyAggregate
        .Register(Draft(Line()), Content(), Snapshot(total), "New business", "operator", IssuedAt)
        .ShouldSucceed();

    /// <summary>The aggregate of a policy of the given content, as the store would hold it after issue.</summary>
    internal static PolicyAggregate Aggregate(LineDefinition line, PolicyContent content, decimal total) => PolicyAggregate
        .Register(Draft(line, content), content, Snapshot(total), "New business", "operator", IssuedAt)
        .ShouldSucceed();

    /// <summary>The value of a successful result; the test fails with the error otherwise.</summary>
    internal static T ShouldSucceed<T>(this Result<T> result)
    {
        Assert.IsTrue(result.IsSuccess, $"Expected a success, got: {result.Error}");
        return result.Value;
    }

    /// <summary>A successful result without a value.</summary>
    internal static void ShouldSucceed(this Result result) =>
        Assert.IsTrue(result.IsSuccess, $"Expected a success, got: {result.Error}");

    /// <summary>The error of a failed result; the test fails with the given expectation otherwise.</summary>
    internal static Error ShouldFail<T>(this Result<T> result)
    {
        Assert.IsTrue(result.IsFailure, "Expected a failure, got a success.");
        return result.Error ?? throw new InvalidOperationException("A failed result carries an error.");
    }

    /// <summary>The error of a failed result that produces no value.</summary>
    internal static Error ShouldFail(this Result result)
    {
        Assert.IsTrue(result.IsFailure, "Expected a failure, got a success.");
        return result.Error ?? throw new InvalidOperationException("A failed result carries an error.");
    }
}

/// <summary>The registry of a test, kept in memory: the ports of the application, implemented by a fake.</summary>
/// <remarks>
/// The fake is deliberately thin. It stores the aggregate and answers it, and it refuses a number the
/// registry holds and a write that would drop a version or an entry — the rules the store owns — so a test
/// sees the same contract a browser or a server would give it.
/// </remarks>
internal sealed class InMemoryPolicyRepository : IPolicyRepository, ITransactionRepository
{
    private readonly Dictionary<Guid, PolicyAggregate> _policies = [];

    /// <summary>The aggregates the registry holds, in the order they were written.</summary>
    internal IReadOnlyCollection<PolicyAggregate> Policies => _policies.Values;

    /// <summary>Adds a policy the registry does not hold yet, as a seeded store would.</summary>
    internal void Seed(PolicyAggregate aggregate) => _policies[aggregate.Policy.PolicyId] = aggregate;

    /// <inheritdoc />
    public ValueTask<Result<PolicyRegistryPage>> ListAsync(
        PolicyRegistryQuery query,
        DateOnly asOf,
        CancellationToken cancellationToken = default)
    {
        List<PolicyRegistryRow> rows = [.. _policies.Values
            .Where(policy => query.Status is not { } status || policy.Policy.Status == status)
            .Where(policy => query.LobCode is not { } lob || string.Equals(policy.Policy.LobCode, lob, StringComparison.Ordinal))
            .Select(policy => new PolicyRegistryRow
            {
                PolicyId = policy.Policy.PolicyId,
                PolicyNumber = policy.Policy.PolicyNumber,
                InsuredName = "Anna Ozola",
                LobCode = policy.Policy.LobCode,
                CurrencyCode = policy.Policy.CurrencyCode,
                Status = policy.Policy.Status,
                Reading = policy.Read(asOf),
                EffectiveDate = policy.Policy.Term.EffectiveDate,
                IssuedAt = policy.Policy.IssuedAt,
                ExpirationDate = policy.Policy.Term.ExpirationDate,
                CancellationEffectiveDate = policy.Policy.Cancellation?.EffectiveDate,
                CurrentVersionNumber = policy.Policy.CurrentVersionNumber,
                VersionPremium = policy.CurrentVersion.VersionPremium,
                InForcePremium = policy.InForcePremium(asOf),
                WrittenPremium = policy.WrittenPremium,
                RefundedPremium = policy.RefundedPremium,
                LastTransactionDate = policy.LastTransactionDate,
            })];

        return ValueTask.FromResult(Result.Success(new PolicyRegistryPage
        {
            Rows = [.. rows.OrderBy(row => row.PolicyNumber, StringComparer.Ordinal)],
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
        Dictionary<PolicyStatus, int> counts = [];
        foreach (PolicyAggregate policy in _policies.Values)
        {
            counts[policy.Policy.Status] = counts.GetValueOrDefault(policy.Policy.Status) + 1;
        }

        List<PolicyTransaction> entries = [.. _policies.Values.SelectMany(policy => policy.Transactions)];

        PolicyRegistryLine[] lines = [.. _policies.Values
            .GroupBy(policy => policy.Policy.LobCode, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new PolicyRegistryLine
            {
                LobCode = group.Key,
                Policies = group.Count(),
                InForcePremium = group.Sum(policy => policy.InForcePremium(asOf)),
            })];

        return ValueTask.FromResult(Result.Success(new PolicyRegistrySummary
        {
            Policies = _policies.Count,
            StatusCounts = counts,
            Lines = lines,
            CurrencyCode = _policies.Count > 0 ? _policies.Values.First().Policy.CurrencyCode : "EUR",
            InForcePremium = _policies.Values.Sum(policy => policy.InForcePremium(asOf)),
            WrittenPremium = entries.Sum(entry => entry.PremiumChange),
            RefundedPremium = -entries
                .Where(entry => entry.Type == PolicyTransactionType.Cancellation)
                .Sum(entry => entry.PremiumChange),
            Cancellations = entries.Count(entry => entry.Type == PolicyTransactionType.Cancellation),
            AsOf = asOf,
        }));
    }

    /// <inheritdoc />
    public ValueTask<Result<PolicyAggregate>> OpenAsync(Guid policyId, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(_policies.TryGetValue(policyId, out PolicyAggregate? policy)
            ? Result.Success(policy)
            : Result.Failure<PolicyAggregate>(Error.Of(RegistryRuleCodes.NotFound, $"No policy {policyId:D}.")));

    /// <inheritdoc />
    public ValueTask<Result> AddAsync(PolicyAggregate aggregate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        if (_policies.ContainsKey(aggregate.Policy.PolicyId)
            || _policies.Values.Any(policy => string.Equals(
                policy.Policy.PolicyNumber,
                aggregate.Policy.PolicyNumber,
                StringComparison.Ordinal)))
        {
            return ValueTask.FromResult(Result.Failure(
                Error.Of(RegistryRuleCodes.NumberDuplicate, "The registry already holds the policy.")));
        }

        _policies[aggregate.Policy.PolicyId] = aggregate;
        return ValueTask.FromResult(Result.Success());
    }

    /// <inheritdoc />
    public ValueTask<Result> SaveAsync(PolicyAggregate aggregate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        if (!_policies.TryGetValue(aggregate.Policy.PolicyId, out PolicyAggregate? stored))
        {
            return ValueTask.FromResult(Result.Failure(
                Error.Of(RegistryRuleCodes.NotFound, "The registry holds no such policy.")));
        }

        if (aggregate.Versions.Count < stored.Versions.Count || aggregate.Transactions.Count < stored.Transactions.Count)
        {
            return ValueTask.FromResult(Result.Failure(
                Error.Of(RegistryRuleCodes.VersionImmutable, "A stored version is never removed.")));
        }

        _policies[aggregate.Policy.PolicyId] = aggregate;
        return ValueTask.FromResult(Result.Success());
    }

    /// <inheritdoc />
    public ValueTask<Result<bool>> ContainsPolicyNumberAsync(
        string policyNumber,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Result.Success(_policies.Values.Any(policy => string.Equals(
            policy.Policy.PolicyNumber,
            policyNumber,
            StringComparison.Ordinal))));

    /// <inheritdoc />
    public ValueTask<Result<IReadOnlyList<PolicyTransaction>>> ReadJournalAsync(
        Guid policyId,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(_policies.TryGetValue(policyId, out PolicyAggregate? policy)
            ? Result.Success(policy.Transactions)
            : Result.Failure<IReadOnlyList<PolicyTransaction>>(
                Error.Of(RegistryRuleCodes.NotFound, $"No policy {policyId:D}.")));

    /// <inheritdoc />
    public ValueTask<Result<IReadOnlyList<PolicyTransaction>>> SearchAsync(
        PolicyTransactionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        PolicyTransaction[] entries = [.. _policies.Values
            .SelectMany(policy => policy.Transactions)
            .Where(entry => query.PolicyId is not { } policyId || entry.PolicyId == policyId)
            .Where(entry => query.Type is not { } type || entry.Type == type)
            .Where(entry => query.From is not { } from || entry.TransactionDate >= from)
            .Where(entry => query.To is not { } to || entry.TransactionDate <= to)
            .OrderByDescending(entry => entry.TransactionDate)
            .ThenByDescending(entry => entry.Sequence)
            .Take(query.NormalizedCount)];

        return ValueTask.FromResult(Result.Success<IReadOnlyList<PolicyTransaction>>(entries));
    }
}

/// <summary>The catalog of a test: one line, without the mock adapters.</summary>
internal sealed class FakeLineCatalog(params LineDefinition[] lines) : ILineCatalog
{
    /// <inheritdoc />
    public IReadOnlyList<LineDefinition> Lines => lines;
}

/// <summary>The rating service of a test: it answers the snapshot the test set, and prices nothing.</summary>
internal sealed class FakeRatingService(PremiumSnapshot snapshot) : IRatingService
{
    /// <summary>The request the service was last asked to price.</summary>
    internal RatingRequest? LastRequest { get; private set; }

    /// <inheritdoc />
    public Result<PremiumSnapshot> Rate(LineDefinition line, RatingRequest request)
    {
        LastRequest = request;
        return Result.Success(snapshot);
    }
}

/// <summary>The clock of a test: a fixed moment and its day.</summary>
internal sealed class TestClock(DateTimeOffset now) : IClock
{
    /// <inheritdoc />
    public DateTimeOffset Now => now;

    /// <inheritdoc />
    public DateOnly Today => DateOnly.FromDateTime(now.UtcDateTime);
}
