using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using PilotPolicyAdmin.Application;
using PilotPolicyAdmin.Infrastructure.Mock;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI;

/// <summary>
/// The composition root of the client (ARCHITECTURE.md §2, §4.4). This is the only type that may name
/// an adapter: everything below it is registered here and resolved by the container.
/// </summary>
public static class Program
{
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

        await builder.Build().RunAsync();
    }
}
