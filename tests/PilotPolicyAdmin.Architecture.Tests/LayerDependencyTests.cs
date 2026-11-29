using System.Reflection;
using NetArchTest.Rules;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Policies;
using TestResult = NetArchTest.Rules.TestResult;

namespace PilotPolicyAdmin.Architecture.Tests;

/// <summary>
/// The dependency rules of ARCHITECTURE.md §4. One test per rule, citing it: a rule not covered by a
/// test is not a rule (§8.2).
/// </summary>
[TestClass]
public sealed class LayerDependencyTests
{
    private const string ComponentLibrary = "Microsoft.AspNetCore.Components";
    private const string AspNetCore = "Microsoft.AspNetCore";
    private const string JsInterop = "Microsoft.JSInterop";
    private const string Serialization = "System.Text.Json";
    private const string ServiceContainer = "Microsoft.Extensions.DependencyInjection";
    private const string Logging = "Microsoft.Extensions.Logging";
    private const string ComponentUi = "MudBlazor";
    private const string Http = "System.Net.Http";

    private static readonly string[] DomainForbiddenDependencies =
    [
        AspNetCore,
        JsInterop,
        Serialization,
        ServiceContainer,
        Logging,
        ComponentUi,
        Http,
    ];

    private static readonly string[] ApplicationForbiddenDependencies =
    [
        AspNetCore,
        JsInterop,
        ComponentUi,
        Http,
        "PilotPolicyAdmin.Infrastructure.Mock",
        "PilotPolicyAdmin.UI",
    ];

    private static readonly string[] MockForbiddenDependencies =
    [
        ComponentLibrary,
        ComponentUi,
        "PilotPolicyAdmin.UI",
    ];

    // §4.1 — Domain references no project and no framework package: BCL only.
    [TestMethod]
    public void Domain_DependsOnNothingButTheBcl()
    {
        TestResult result = Types.InAssembly(Layers.Domain)
            .ShouldNot()
            .HaveDependencyOnAny(DomainForbiddenDependencies)
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.1");
    }

    // §4.1 — Domain references no project at all.
    [TestMethod]
    public void Domain_ReferencesNoProject()
    {
        string[] projectReferences = ReferencedProjectNames(Layers.Domain);

        Assert.IsEmpty(projectReferences, "Domain references a project of the solution.");
    }

    // §4.2 — Application references Domain and the BCL, plus the DI abstractions, and nothing else.
    [TestMethod]
    public void Application_DependsOnDomainAndTheBclOnly()
    {
        TestResult result = Types.InAssembly(Layers.Application)
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationForbiddenDependencies)
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.2");
    }

    // §4.3 — Infrastructure.Mock depends on Application and Domain, never on the UI or a component library.
    [TestMethod]
    public void MockInfrastructure_DependsOnNoUiAndNoComponentLibrary()
    {
        TestResult result = Types.InAssembly(Layers.MockInfrastructure)
            .ShouldNot()
            .HaveDependencyOnAny(MockForbiddenDependencies)
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.3");
    }

    // §4.3, §3.4 — ports are declared by Application, never by an adapter.
    [TestMethod]
    public void MockInfrastructure_DeclaresNoPort()
    {
        IEnumerable<Type> publicInterfaces = Types.InAssembly(Layers.MockInfrastructure)
            .That().AreInterfaces().And().ArePublic()
            .GetTypes();

        Assert.IsEmpty(publicInterfaces, "Infrastructure.Mock declares a public interface; ports belong to Application.Abstractions.");
    }

    // §4.4 — Program is the only type of the UI assembly that may name an adapter.
    [TestMethod]
    public void Ui_NamesAnAdapterOnlyInTheCompositionRoot()
    {
        TestResult result = Types.InAssembly(Layers.Ui)
            .That().DoNotHaveName(nameof(PilotPolicyAdmin.UI.Program))
            .ShouldNot()
            .HaveDependencyOn("PilotPolicyAdmin.Infrastructure.Mock")
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.4");
    }

    // §4.5 — no project references a test project.
    [TestMethod]
    public void NoProductionAssembly_ReferencesATestAssembly()
    {
        foreach (Assembly assembly in Layers.All)
        {
            string[] testReferences = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? string.Empty)
                .Where(name => name.EndsWith(".Tests", StringComparison.Ordinal))
                .ToArray();

            Assert.IsEmpty(testReferences, $"{assembly.GetName().Name} references a test assembly.");
        }
    }

    // §4.6 — Application and Domain never reference the mock adapters.
    [TestMethod]
    public void ApplicationAndDomain_DoNotReferenceTheMockAdapters()
    {
        TestResult result = Types.InAssemblies([Layers.Domain, Layers.Application])
            .ShouldNot()
            .HaveDependencyOn("PilotPolicyAdmin.Infrastructure.Mock")
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.6");
    }

    // §4.7 — a use case is the sealed class in Application/Policies.
    [TestMethod]
    public void UseCases_AreSealed()
    {
        TestResult result = Types.InAssembly(Layers.Application)
            .That().ResideInNamespace("PilotPolicyAdmin.Application.Policies")
            .And().AreClasses()
            .Should().BeSealed()
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.7");
    }

    // §4.7 — the use cases of the registry are sealed too: a use case is one of them wherever it lives.
    [TestMethod]
    public void UseCasesOfTheRegistry_AreSealed()
    {
        TestResult result = Types.InAssembly(Layers.Application)
            .That().ResideInNamespace("PilotPolicyAdmin.Application.Registry")
            .And().AreClasses()
            .Should().BeSealed()
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.7");
    }

    // §10 — the registry has no delete. No port of the application offers to remove a policy, a version,
    // an endorsement or a transaction, because the record of a contract is never removed.
    [TestMethod]
    public void TheRegistryPorts_DeclareNoDelete()
    {
        Type[] ports =
        [
            typeof(IPolicyRepository),
            typeof(ITransactionRepository),
        ];

        string[] removing = [.. ports
            .SelectMany(port => port.GetMethods())
            .Select(method => method.Name)
            .Where(name => name.StartsWith("Delete", StringComparison.Ordinal)
                || name.StartsWith("Remove", StringComparison.Ordinal)
                || name.StartsWith("Drop", StringComparison.Ordinal)
                || name.StartsWith("Replace", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)];

        Assert.IsEmpty(removing, "A registry port declares a method that removes or replaces history.");
    }

    // §4.8 — a use case never touches a browser capability.
    [TestMethod]
    public void Application_HasNoBrowserCapability()
    {
        TestResult result = Types.InAssembly(Layers.Application)
            .ShouldNot()
            .HaveDependencyOnAny(JsInterop, Http, ComponentLibrary)
            .GetResult();

        RuleAssertions.AssertHolds(result, "§4.8");
    }

    private static string[] ReferencedProjectNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => name.StartsWith("PilotPolicyAdmin", StringComparison.Ordinal))
            .ToArray();
}
