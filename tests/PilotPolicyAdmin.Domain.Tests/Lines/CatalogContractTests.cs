using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Lines;

/// <summary>The lookups a catalog offers its readers: a coverage, a question, a limit set, a factor's scope.</summary>
[TestClass]
public sealed class CatalogContractTests
{
    [TestMethod]
    public void Prices_WithTheWildcard_PricesEveryCoverage()
    {
        FactorDefinition territory = Factor(appliesTo: ["*"]);

        Assert.IsTrue(territory.Prices("AUTO_TOWING"));
        Assert.IsTrue(territory.Prices("AUTO_LIAB_BI"));
    }

    [TestMethod]
    public void Prices_WithNamedCoverages_PricesOnlyThose()
    {
        FactorDefinition theft = Factor(appliesTo: ["AUTO_COLL"]);

        Assert.IsTrue(theft.Prices("AUTO_COLL"));
        Assert.IsFalse(theft.Prices("AUTO_TOWING"));
    }

    [TestMethod]
    public void FindCoverage_WithoutTheCode_ReturnsNull()
    {
        Assert.IsNull(TestLines.Auto().FindCoverage("AUTO_GLASS"));
    }

    [TestMethod]
    public void FindQuestion_WithoutTheCode_ReturnsNull()
    {
        Assert.IsNull(TestLines.Auto().FindQuestion("Q_AUTO_UNKNOWN"));
    }

    [TestMethod]
    public void FindLimitSet_WithoutTheKey_ReturnsNull()
    {
        CoverageDefinition collision = TestLines.Auto().FindCoverage("AUTO_COLL")
            ?? throw new InvalidOperationException("The test line offers collision.");

        Assert.IsNull(collision.FindLimitSet("COLL_999"));
        Assert.IsNotNull(collision.FindLimitSet("COLL_ACV"));
    }

    private static FactorDefinition Factor(IReadOnlyList<string> appliesTo) => new()
    {
        Code = "AUTO_TEST",
        Label = "Test factor",
        Kind = FactorKind.Choice,
        Source = "Q_AUTO_GARAGING",
        AppliesTo = appliesTo,
        Bands = [new FactorBand("RIGA", "Riga", null, null, 1.1m)],
    };
}
