using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using PilotPolicyAdmin.Application;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Infrastructure.Mock;
using PilotPolicyAdmin.Infrastructure.Mock.Registry.Seed;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The application of the pilot over a browser storage that keeps what is written: the registry, the journal
/// and the wizard of the draft, composed as <c>Program</c> composes them.
/// </summary>
/// <remarks>
/// <para>
/// A test of what the store keeps cannot run through bUnit's interop, which records a call without answering
/// a later one with what an earlier one stored. This harness registers the adapters of the application over
/// <see cref="InMemoryLocalStorage"/> instead, so a policy written by a use case is a string in the storage
/// and a policy read back is that string replayed — the same path the browser takes.
/// </para>
/// <para>
/// <see cref="Reload"/> is a new session over the same storage: a new container, new adapters and a new
/// wizard, with nothing in memory carried over. It is the reload of the acceptance criterion, and the only
/// way a test can tell a store that persists from a cache that holds.
/// </para>
/// </remarks>
internal sealed class ApplicationOverStorage : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly IServiceScope _scope;

    private ApplicationOverStorage(ServiceProvider services, InMemoryLocalStorage storage, FixedClock clock)
    {
        _services = services;
        _scope = services.CreateScope();
        Storage = storage;
        Clock = clock;
    }

    /// <summary>The storage the application writes to, and reads from.</summary>
    internal InMemoryLocalStorage Storage { get; }

    /// <summary>The day the registry is read on, and the moment a change is recorded.</summary>
    internal FixedClock Clock { get; }

    /// <summary>The registry the application writes its policies to.</summary>
    internal IPolicyRepository Registry => Resolve<IPolicyRepository>();

    /// <summary>The journal of the registry.</summary>
    internal ITransactionRepository Journal => Resolve<ITransactionRepository>();

    /// <summary>The session of the wizard, as a page of the application resolves it.</summary>
    internal WizardSession Session => Resolve<WizardSession>();

    /// <summary>Starts the application over a storage and a clock.</summary>
    /// <param name="storage">The browser storage, or <see langword="null"/> for an empty one.</param>
    /// <param name="clock">The clock, or <see langword="null"/> for a day the book of the pilot is read on.</param>
    /// <returns>The application, with its container ready.</returns>
    internal static ApplicationOverStorage Start(InMemoryLocalStorage? storage = null, FixedClock? clock = null)
    {
        InMemoryLocalStorage browser = storage ?? new InMemoryLocalStorage();
        FixedClock fixedClock = clock ?? new FixedClock(new DateTimeOffset(2027, 3, 15, 8, 30, 0, TimeSpan.Zero));

        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<IJSRuntime>(browser);
        services.AddApplication();
        services.AddMockInfrastructure();

        // The clock is the last registration of the port, so it is the one the container resolves: every use
        // case of the test reads the same day, and a document built twice is the same document.
        services.AddSingleton<IClock>(fixedClock);
        services.AddScoped<WizardSession>();

        return new ApplicationOverStorage(services.BuildServiceProvider(), browser, fixedClock);
    }

    /// <summary>The same application after a reload of the page: the storage, and nothing else, in common.</summary>
    /// <returns>The application a fresh page load would run.</returns>
    internal ApplicationOverStorage Reload() => Start(Storage.Reopen(), Clock);

    /// <summary>Installs the seeded book of the pilot, as the first load of the application does.</summary>
    /// <returns>Success, or the reason the book was not installed.</returns>
    internal async ValueTask<Result> SeedAsync() =>
        await Resolve<RegistrySeeder>().SeedAsync().ConfigureAwait(false);

    /// <summary>A service of the container.</summary>
    /// <typeparam name="T">The service.</typeparam>
    internal T Resolve<T>()
        where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    /// <inheritdoc />
    public void Dispose()
    {
        _scope.Dispose();
        _services.Dispose();
    }
}
