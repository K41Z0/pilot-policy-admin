using Microsoft.Extensions.DependencyInjection;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Application.Registry;

namespace PilotPolicyAdmin.Application;

/// <summary>The composition of the application layer: its use cases and nothing else.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the use cases of the draft lifecycle and of the registry. A use case is stateless, so the
    /// lifetime only decides how often one is created — the draft or the policy it changes is passed to it,
    /// never held by it (ARCHITECTURE.md §4.7). The ports a use case needs are registered by the adapter that
    /// implements them.
    /// </summary>
    /// <exception cref="ArgumentNullException">The service collection is null.</exception>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<StartPolicyDraft>();
        services.AddScoped<SaveParty>();
        services.AddScoped<RemoveParty>();
        services.AddScoped<SaveInsuredObject>();
        services.AddScoped<SetPolicyForm>();
        services.AddScoped<SelectCoverage>();
        services.AddScoped<AnswerQuestion>();
        services.AddScoped<RateDraft>();
        services.AddScoped<ValidateDraft>();
        services.AddScoped<BindPolicy>();
        services.AddScoped<IssuePolicy>();
        services.AddScoped<SavePolicyDraft>();
        services.AddScoped<ImportPolicyDocument>();
        services.AddScoped<RestorePolicyDraft>();

        services.AddScoped<RegisterIssuedPolicy>();
        services.AddScoped<OpenPolicy>();
        services.AddScoped<PreviewEndorsement>();
        services.AddScoped<ApplyEndorsement>();
        services.AddScoped<CancelPolicy>();
        services.AddScoped<ReadOverview>();

        return services;
    }
}
