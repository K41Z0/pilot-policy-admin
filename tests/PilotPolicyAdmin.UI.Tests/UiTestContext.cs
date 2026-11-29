using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using PilotPolicyAdmin.Application;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Infrastructure.Mock;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests;

/// <summary>
/// The context of a user interface test: the composition of the application, the services of the interface,
/// and the host that makes a page renderable on its own.
/// </summary>
/// <remarks>
/// The container is composed as <c>Program</c> composes it — the application, the mock adapters, the services
/// of the interface — and it is the same container in every test, so a test exercises the real catalog, the
/// real clock and the real draft of the wizard rather than a fixture that might drift.
/// </remarks>
public abstract class UiTestContext : BunitContext
{
    protected UiTestContext()
    {
        Services.AddApplication();
        Services.AddMockInfrastructure();
        Services.AddMudServices();

        // The wizard writes the draft to the store of its port. A test keeps the documents in memory instead
        // of the browser's localStorage, so a test can look at what was stored and start a second session as
        // a reload of the page would; the adapter itself is tested against bUnit's JavaScript interop.
        InMemoryPolicyDraftStore store = new();
        Services.AddSingleton(store);
        Services.AddSingleton<IPolicyDraftStore>(store);

        Services.AddScoped<LocalizationService>();
        Services.AddScoped<ThemeService>();
        Services.AddScoped<UiText>();
        Services.AddScoped<PolicyText>();
        Services.AddScoped<WizardSession>();
        Services.AddScoped<EndorsementSession>();

        // As Program composes it: the words of MudBlazor come from the resources of the application.
        Services.AddTransient<MudLocalizer, MudUiLocalizer>();

        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    /// <summary>The store of the documents the wizard writes to.</summary>
    internal InMemoryPolicyDraftStore Store => Resolve<InMemoryPolicyDraftStore>();

    /// <summary>A second session over the same container, as a reload of the page creates it.</summary>
    protected WizardSession NewSession() => ActivatorUtilities.CreateInstance<WizardSession>(Services);

    /// <summary>A service of the container.</summary>
    protected T Resolve<T>()
        where T : notnull => Services.GetRequiredService<T>();

    /// <summary>Fills the draft of a line with a complete quote, through the use cases the wizard calls.</summary>
    protected static void Complete(WizardSession session, string lobCode) =>
        QuoteFlow.Complete(session, lobCode);

    /// <summary>
    /// Issues the draft of a session and writes it to the registry, waiting for the write the way the review
    /// step does.
    /// </summary>
    /// <remarks>
    /// The registry ports are asynchronous (ARCHITECTURE.md §4.16) and the localStorage adapter answers in the
    /// same turn, so a test of the wizard can wait for it without turning every test of the document into an
    /// asynchronous one.
    /// </remarks>
    protected static Result Issue(WizardSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.IssueAsync().AsTask().GetAwaiter().GetResult();
    }

    /// <summary>Renders a component of the application inside the host that provides its surroundings.</summary>
    protected IRenderedComponent<TestHost> RenderInHost<TComponent>(params (string Name, object? Value)[] parameters)
        where TComponent : IComponent =>
        Render<TestHost>(host => host.Add(
            value => value.ChildContent,
            builder =>
            {
                builder.OpenComponent<TComponent>(0);
                int index = 1;
                foreach ((string name, object? parameter) in parameters)
                {
                    builder.AddAttribute(index++, name, parameter);
                }

                builder.CloseComponent();
            }));
}
