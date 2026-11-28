using System.Reflection;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI;
using MockLineCatalog = PilotPolicyAdmin.Infrastructure.Mock.LineCatalog.LineCatalog;

namespace PilotPolicyAdmin.Architecture.Tests;

/// <summary>
/// The layer registry (ARCHITECTURE.md §8.1). Every layer is anchored on a type that must exist, so a
/// rename breaks this file instead of silently aiming a rule at a namespace that is no longer there.
/// </summary>
internal static class Layers
{
    internal static Assembly Domain { get; } = typeof(Policy).Assembly;

    internal static Assembly Application { get; } = typeof(ILineCatalog).Assembly;

    internal static Assembly MockInfrastructure { get; } = typeof(MockLineCatalog).Assembly;

    internal static Assembly Ui { get; } = typeof(Program).Assembly;

    /// <summary>The production assemblies, in the order ARCHITECTURE.md §2 draws them.</summary>
    internal static IReadOnlyList<Assembly> All { get; } = [Domain, Application, MockInfrastructure, Ui];
}
