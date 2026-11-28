using Microsoft.Extensions.DependencyInjection;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;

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

        return services;
    }
}
