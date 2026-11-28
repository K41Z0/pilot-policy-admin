using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using PilotPolicyAdmin.Application;
using PilotPolicyAdmin.Infrastructure.Mock;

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

        await builder.Build().RunAsync();
    }
}
