using Microsoft.Extensions.DependencyInjection;

namespace PilotPolicyAdmin.Application;

/// <summary>The composition of the application layer: its use cases and nothing else.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the use cases of the draft lifecycle. The first use case arrives with the policy
    /// slice; until then the method composes no services.
    /// </summary>
    /// <exception cref="ArgumentNullException">The service collection is null.</exception>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }
}
