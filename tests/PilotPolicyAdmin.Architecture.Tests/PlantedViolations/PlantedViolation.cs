using Microsoft.AspNetCore.Components;

namespace PilotPolicyAdmin.Architecture.Tests.PlantedViolations;

/// <summary>
/// A type that depends on the component library on purpose. It belongs to no layer: the expressivity
/// test uses it to prove that the dependency rules can fail (ARCHITECTURE.md §8.1).
/// </summary>
public sealed class PlantedViolation
{
    public static MarkupString Describe() => new("<span>a component dependency</span>");
}
