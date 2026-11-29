using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MudBlazor;
using MudBlazor.Services;
using PilotPolicyAdmin.Application;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Infrastructure.Mock;
using PilotPolicyAdmin.Infrastructure.Mock.Registry.Seed;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI;

/// <summary>
/// The composition root of the client (ARCHITECTURE.md §2, §4.4). This is the only type that may name
/// an adapter: everything below it is registered here and resolved by the container.
/// </summary>
public static class Program
{
    private static readonly Action<ILogger, string, Exception?> SeedFailed = LoggerMessage.Define<string>(
        LogLevel.Error,
        new EventId(1, "RegistrySeedFailed"),
        "The seeded registry was not installed: {Reason}.");

    public static async Task Main(string[] args)
    {
        WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        builder.RootComponents.Add<HeadOutlet>("head::after");

        builder.Services.AddApplication();
        builder.Services.AddMockInfrastructure();
        builder.Services.AddMudServices();

        // The state of the user interface: the language, the theme and the draft of the wizard. Scoped, so
        // one per browser tab: two tabs are two policies being written.
        builder.Services.AddScoped<LocalizationService>();
        builder.Services.AddScoped<ThemeService>();
        builder.Services.AddScoped<UiText>();
        builder.Services.AddScoped<PolicyText>();
        builder.Services.AddScoped<WizardSession>();
        builder.Services.AddScoped<EndorsementSession>();

        // The words MudBlazor owns — the buttons of the stepper — read from the resources of the application
        // like every other string, so switching the language reaches them too.
        builder.Services.AddTransient<MudLocalizer, MudUiLocalizer>();

        WebAssemblyHost host = builder.Build();
        await InstallSeedAsync(host.Services).ConfigureAwait(false);
        await host.RunAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Writes the seeded book of the pilot on the first load of the application, and never again: a registry
    /// that holds a policy is not a registry to seed (docs/phase2-domain.md §5).
    /// </summary>
    /// <remarks>
    /// A book that cannot be installed is reported and the application starts anyway: the registry is empty
    /// and the wizard still writes a policy of its own, which is a worse demonstration but not a broken page.
    /// </remarks>
    private static async Task InstallSeedAsync(IServiceProvider services)
    {
        using IServiceScope scope = services.GetRequiredService<IServiceScopeFactory>().CreateScope();

        Result installed = await scope.ServiceProvider
            .GetRequiredService<RegistrySeeder>()
            .SeedAsync()
            .ConfigureAwait(false);
        if (installed.IsFailure)
        {
            SeedFailed(
                scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(Program)),
                installed.Error!.ToString(),
                null);
        }
    }
}
