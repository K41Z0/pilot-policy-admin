using Microsoft.Extensions.DependencyInjection;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Registry;
using PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;
using PilotPolicyAdmin.Infrastructure.Mock.Registry;
using PilotPolicyAdmin.Infrastructure.Mock.Registry.Seed;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// A test of the registry pages: the application composed as <c>Program</c> composes it, over a browser
/// storage that keeps what is written and a clock that fixes the day the book is read on.
/// </summary>
/// <remarks>
/// The registry pages read through the ports of the application, so a test gives them the real adapter of the
/// mock over <see cref="InMemoryLocalStorage"/> rather than bUnit's interop, which records a call without
/// answering a later one with what an earlier one stored. The clock is fixed so the seeded book always holds
/// the same policies on the same days, and so the readings of a row are the ones a test can name.
/// </remarks>
public abstract class RegistryUiTestContext : UiTestContext
{
    private readonly InMemoryLocalStorage _storage = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2027, 3, 15, 8, 30, 0, TimeSpan.Zero));

    protected RegistryUiTestContext()
    {
        LocalStoragePolicyRepository repository = new(_storage, new LineCatalog());
        Services.AddSingleton(repository);
        Services.AddSingleton<IPolicyRepository>(repository);
        Services.AddSingleton<ITransactionRepository>(repository);
        Services.AddSingleton<IClock>(_clock);
    }

    /// <summary>The day the registry is read on, and the moment a change is recorded.</summary>
    internal FixedClock Clock => _clock;

    /// <summary>The browser storage the registry writes to, and reads from.</summary>
    internal InMemoryLocalStorage Storage => _storage;

    /// <summary>Installs the seeded book of the pilot, as the first load of the application does.</summary>
    internal Result Seed()
    {
        Result seeded = Resolve<RegistrySeeder>().SeedAsync().AsTask().GetAwaiter().GetResult();
        Assert.IsTrue(seeded.IsSuccess, seeded.Error?.ToString());
        return seeded;
    }

    /// <summary>The rows the registry answers a query with, on the day of the test.</summary>
    internal IReadOnlyList<PolicyRegistryRow> Rows(PolicyRegistryQuery? query = null)
    {
        Result<PolicyRegistryPage> page = Resolve<IPolicyRepository>()
            .ListAsync(query ?? PolicyRegistryQuery.All, _clock.Today)
            .AsTask()
            .GetAwaiter()
            .GetResult();

        Assert.IsTrue(page.IsSuccess, page.Error?.ToString());
        return page.Value.Rows;
    }

    /// <summary>A policy of the registry, as opening it reads it.</summary>
    internal PolicyAggregate Open(Guid policyId)
    {
        Result<PolicyAggregate> opened = Resolve<IPolicyRepository>()
            .OpenAsync(policyId)
            .AsTask()
            .GetAwaiter()
            .GetResult();

        Assert.IsTrue(opened.IsSuccess, opened.Error?.ToString());
        return opened.Value;
    }
}
