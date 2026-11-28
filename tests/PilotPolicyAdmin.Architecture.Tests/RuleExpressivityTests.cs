using NetArchTest.Rules;
using PilotPolicyAdmin.Architecture.Tests.PlantedViolations;
using TestResult = NetArchTest.Rules.TestResult;

namespace PilotPolicyAdmin.Architecture.Tests;

/// <summary>
/// ARCHITECTURE.md §8.1: the expressivity of the rules is proven on a planted violation with a negative
/// control, before and after they are written. A rule that cannot fail is not a rule.
/// </summary>
[TestClass]
public sealed class RuleExpressivityTests
{
    private const string ComponentLibrary = "Microsoft.AspNetCore.Components";
    private const string MockAdapters = "PilotPolicyAdmin.Infrastructure.Mock";

    [TestMethod]
    public void TheDependencyRule_FailsOnAPlantedViolation()
    {
        TestResult result = Types.InAssembly(typeof(PlantedViolation).Assembly)
            .That().HaveNameEndingWith(nameof(PlantedViolation))
            .ShouldNot().HaveDependencyOn(ComponentLibrary)
            .GetResult();

        RuleAssertions.AssertCatches(result, $"a dependency on {ComponentLibrary}");
    }

    [TestMethod]
    public void TheDependencyRule_PassesOnItsNegativeControl()
    {
        TestResult result = Types.InAssembly(typeof(NegativeControl).Assembly)
            .That().HaveNameEndingWith(nameof(NegativeControl))
            .ShouldNot().HaveDependencyOn(ComponentLibrary)
            .GetResult();

        Assert.IsTrue(result.IsSuccessful, "The control has no such dependency, so the rule must accept it.");
    }

    [TestMethod]
    public void TheCompositionRootRule_FailsOnAnAdapterOutsideProgram()
    {
        TestResult result = Types.InAssembly(typeof(PlantedAdapterLeak).Assembly)
            .That().HaveNameEndingWith(nameof(PlantedAdapterLeak))
            .And().DoNotHaveName("Program")
            .ShouldNot().HaveDependencyOn(MockAdapters)
            .GetResult();

        RuleAssertions.AssertCatches(result, $"a dependency on {MockAdapters} outside the composition root");
    }
}
