using TestResult = NetArchTest.Rules.TestResult;

namespace PilotPolicyAdmin.Architecture.Tests;

/// <summary>A rule is green only when it ran and nothing failed it.</summary>
internal static class RuleAssertions
{
    internal static void AssertHolds(TestResult result, string rule)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!result.IsSuccessful)
        {
            string offenders = string.Join(", ", result.FailingTypeNames ?? []);
            Assert.Fail($"{rule} is violated by: {offenders}");
        }
    }

    internal static void AssertCatches(TestResult result, string what)
    {
        ArgumentNullException.ThrowIfNull(result);

        Assert.IsFalse(result.IsSuccessful, $"{what} was not detected, so the rule that should catch it cannot fail.");
    }
}
