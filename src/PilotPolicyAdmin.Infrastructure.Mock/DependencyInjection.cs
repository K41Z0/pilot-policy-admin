using Microsoft.Extensions.DependencyInjection;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Infrastructure.Mock.DraftStore;
using PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;
using PilotPolicyAdmin.Infrastructure.Mock.Rating;
using PilotPolicyAdmin.Infrastructure.Mock.Registry;
using PilotPolicyAdmin.Infrastructure.Mock.Registry.Seed;
using PilotPolicyAdmin.Infrastructure.Mock.Runtime;

namespace PilotPolicyAdmin.Infrastructure.Mock;

/// <summary>
/// The composition of the mock adapters: one registration per port of the application layer
/// (ARCHITECTURE.md §4.3, §4.6). Replacing this project with a backend client replaces these lines only.
/// </summary>
public static class DependencyInjection
{
    /// <summary>Registers the mock implementations of the application ports.</summary>
    /// <exception cref="ArgumentNullException">The service collection is null.</exception>
    public static IServiceCollection AddMockInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ILineCatalog, LineCatalog.LineCatalog>();
        services.AddSingleton<IRatingService, RatingService>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPolicyNumberGenerator, PolicyNumberGenerator>();
        services.AddSingleton<IPolicyDraftStore, LocalStoragePolicyDraftStore>();

        // The seeded book of the pilot is written once, when the registry is empty, through the same use
        // cases a reader's policy goes through (docs/phase2-domain.md §5).
        services.AddScoped<RegistrySeeder>();

        // The registry and the journal are two views of one store, so one adapter answers both ports: a
        // second instance over the same keys would be a second way to write a policy twice.
        services.AddSingleton<LocalStoragePolicyRepository>();
        services.AddSingleton<IPolicyRepository>(provider => provider.GetRequiredService<LocalStoragePolicyRepository>());
        services.AddSingleton<ITransactionRepository>(provider => provider.GetRequiredService<LocalStoragePolicyRepository>());

        return services;
    }
}
