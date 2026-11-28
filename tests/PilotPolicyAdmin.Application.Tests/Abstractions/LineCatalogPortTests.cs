using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Application.Tests.Abstractions;

[TestClass]
public sealed class LineCatalogPortTests
{
    [TestMethod]
    public void ThePort_IsImplementedByATestFake_WithoutTheMockProject()
    {
        ILineCatalog catalog = new FakeLineCatalog([new LineDefinition("LOB_AUTO")]);

        Assert.HasCount(1, catalog.Lines);
        Assert.AreEqual("LOB_AUTO", catalog.Lines[0].Code);
    }

    [TestMethod]
    public void AddApplication_WithoutAServiceCollection_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => DependencyInjection.AddApplication(null!));
    }

    /// <summary>A fake of the port, owned by this test project (ARCHITECTURE.md §4.5).</summary>
    private sealed class FakeLineCatalog(IReadOnlyList<LineDefinition> lines) : ILineCatalog
    {
        public IReadOnlyList<LineDefinition> Lines => lines;
    }
}
