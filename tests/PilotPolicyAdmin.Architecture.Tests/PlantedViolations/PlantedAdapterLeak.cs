namespace PilotPolicyAdmin.Architecture.Tests.PlantedViolations;

/// <summary>
/// A type that reaches an adapter outside the composition root on purpose, the violation the §4.4 rule
/// must catch (ARCHITECTURE.md §8.1).
/// </summary>
public sealed class PlantedAdapterLeak
{
    public static void Compose() => Infrastructure.Mock.DependencyInjection.AddMockInfrastructure(null!);
}
