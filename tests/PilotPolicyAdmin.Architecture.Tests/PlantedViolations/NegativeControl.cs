namespace PilotPolicyAdmin.Architecture.Tests.PlantedViolations;

/// <summary>
/// The negative control of the expressivity test: a type with no framework dependency, which the same
/// rule must accept. Without it a rule that always fails would look like a rule that works (§8.1).
/// </summary>
public sealed class NegativeControl
{
    public static string Describe() => "no framework dependency";
}
