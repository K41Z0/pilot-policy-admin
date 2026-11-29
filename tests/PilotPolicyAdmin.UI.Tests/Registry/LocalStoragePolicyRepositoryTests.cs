using Bunit;
using Microsoft.JSInterop;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;
using PilotPolicyAdmin.Infrastructure.Mock.Registry;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The localStorage adapter of the registry: the keys it writes, the file it keeps and the policy it reads
/// back (ARCHITECTURE.md §10, docs/phase2-domain.md §5, §11).
/// </summary>
/// <remarks>
/// The test proves the two halves of the port the application relies on: a policy written by the use cases
/// becomes one policy file and one index entry, and a file the store holds becomes the aggregate the page
/// shows — with the versions and the journal of the file, not a projection of them.
/// </remarks>
[TestClass]
public sealed class LocalStoragePolicyRepositoryTests : UiTestContext
{
    private const string IndexKey = "pilot-policy-admin.registry";

    private static readonly Guid PolicyId = Guid.Parse("d81a2f4c-6b35-4c79-8e02-4f6a9d3b1e57");

    [TestMethod]
    public void Add_WritesThePolicyFileAndTheIndexEntry()
    {
        LocalStoragePolicyRepository repository = Adapter();
        PolicyAggregate aggregate = Aggregate();

        Result added = repository.AddAsync(aggregate).AsTask().GetAwaiter().GetResult();

        Assert.IsTrue(added.IsSuccess, $"The policy was not stored: {added.Error}");

        IReadOnlyList<JSRuntimeInvocation> calls = JSInterop.Invocations["localStorage.setItem"];
        Assert.HasCount(2, calls);
        Assert.AreEqual($"pilot-policy-admin.policy.{PolicyId:D}", calls[0].Arguments[0]);
        StringAssert.Contains((string)calls[0].Arguments[1]!, "\"schemaVersion\": \"2.0\"");
        Assert.AreEqual(IndexKey, calls[1].Arguments[0]);
        Assert.AreEqual(PolicyId.ToString("D"), calls[1].Arguments[1]);
    }

    [TestMethod]
    public void Open_ReadsThePolicyTheStorageHolds()
    {
        PolicyAggregate aggregate = Aggregate();
        JSInterop.Setup<string>("localStorage.getItem", $"pilot-policy-admin.policy.{PolicyId:D}")
            .SetResult(File(aggregate));

        PolicyAggregate restored = Adapter().OpenAsync(PolicyId).AsTask().GetAwaiter().GetResult().Value;

        Assert.AreEqual(PolicyId, restored.Policy.PolicyId);
        Assert.HasCount(1, restored.Versions);
        Assert.HasCount(1, restored.Transactions);
        Assert.AreEqual(600.00m, restored.WrittenPremium);
    }

    [TestMethod]
    public void Open_NamesAPolicyTheStorageDoesNotHold()
    {
        JSInterop.Setup<string?>("localStorage.getItem", $"pilot-policy-admin.policy.{PolicyId:D}")
            .SetResult(null);

        Result<PolicyAggregate> opened = Adapter().OpenAsync(PolicyId).AsTask().GetAwaiter().GetResult();

        Assert.IsTrue(opened.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.NotFound, opened.Error!.Code.Value);
    }

    [TestMethod]
    public void AStorageTheBrowserRefuses_IsAFailureWithItsCode()
    {
        JSInterop.Setup<string>("localStorage.getItem", IndexKey)
            .SetException(new JSException("The storage is blocked."));

        Result<PolicyRegistryPage> page = Adapter()
            .ListAsync(PolicyRegistryQuery.All, new DateOnly(2027, 4, 1))
            .AsTask()
            .GetAwaiter()
            .GetResult();

        Assert.IsTrue(page.IsFailure);
        Assert.AreEqual(RegistryRuleCodes.StorageUnavailable, page.Error!.Code.Value);
    }

    /// <summary>The adapter over bUnit's JavaScript interop, with the catalog of the application.</summary>
    private LocalStoragePolicyRepository Adapter() => new(JSInterop.JSRuntime, new LineCatalog());

    /// <summary>The file of a policy, as the store writes it.</summary>
    private static string File(PolicyAggregate aggregate) =>
        Application.Documents.PolicyFileDocumentJson.Serialize(
            Application.Documents.PolicyFileDocumentBuilder.Build(aggregate, new LineCatalog().Lines[0]));

    /// <summary>A one-version policy of the auto line, built without a draft: the store keeps aggregates.</summary>
    private static PolicyAggregate Aggregate()
    {
        DateTimeOffset bound = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset issued = bound.AddHours(1);
        DateTimeOffset registered = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

        PolicyTerm term = PolicyTerm.Create(new DateOnly(2027, 1, 1), new DateOnly(2028, 1, 1)).Value;
        IssuedPolicy policy = new()
        {
            PolicyId = PolicyId,
            PolicyNumber = "AUTO-2026-000417",
            QuoteNumber = "Q-AUTO-2026-000417",
            LobCode = "LOB_AUTO",
            CatalogVersion = 1,
            CurrencyCode = "EUR",
            JurisdictionCode = "LV",
            Term = term,
            BoundAt = bound,
            IssuedAt = issued,
            Status = PolicyStatus.Issued,
            CurrentVersionNumber = 1,
            CreatedAt = new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.Zero),
            UpdatedAt = registered,
        };

        Guid transactionId = Guid.NewGuid();
        PolicyVersion version = PolicyVersion.Write(
            Guid.NewGuid(),
            policy,
            versionNumber: 1,
            transactionId,
            term.EffectiveDate,
            Content(),
            new PremiumSnapshot(
                Guid.NewGuid(),
                "test",
                Rows: [],
                Adjustments: [],
                Net: 600.00m,
                Fees: 0m,
                TaxRate: 0m,
                Tax: 0m,
                Total: 600.00m,
                MinimumPremiumApplied: false),
            "operator",
            registered).Value;

        PolicyTransaction newBusiness = PolicyTransaction.Create(
            transactionId,
            PolicyId,
            sequence: 1,
            PolicyTransactionType.NewBusiness,
            DateOnly.FromDateTime(issued.UtcDateTime),
            term.EffectiveDate,
            600.00m,
            "New business",
            versionNumber: 1,
            endorsement: null,
            cancellation: null,
            "operator",
            registered).Value;

        return PolicyAggregate.Rehydrate(policy, [version], [newBusiness]).Value;
    }

    /// <summary>The content of the policy: one named insured, one vehicle, one coverage.</summary>
    private static PolicyContent Content() => new()
    {
        Parties =
        [
            new Party
            {
                PartyId = Guid.NewGuid(),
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
                ObjectId = Guid.NewGuid(),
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
                CoverageId = Guid.NewGuid(),
                Code = "AUTO_LIAB_PD",
                Category = CoverageCategory.Liability,
                Scope = CoverageScope.PerObject,
                Status = CoverageStatus.Active,
                Limits = [new Limit(LimitScope.PerAccident, 100000m)],
            },
        ],
        Answers = [],
    };
}
