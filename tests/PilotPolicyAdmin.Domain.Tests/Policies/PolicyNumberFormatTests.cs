using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

[TestClass]
public sealed class PolicyNumberFormatTests
{
    [TestMethod]
    public void QuoteNumber_HasTheShapeOfTheDocument()
    {
        string number = PolicyNumberFormat.QuoteNumber("LOB_AUTO", 2026, 417);

        Assert.AreEqual("Q-AUTO-2026-000417", number);
        Assert.IsTrue(PolicyNumberFormat.IsQuoteNumber(number, "LOB_AUTO", 2026));
    }

    [TestMethod]
    public void PolicyNumber_HasTheShapeOfTheDocument()
    {
        string number = PolicyNumberFormat.PolicyNumber("LOB_PROPERTY", 2027, 42);

        Assert.AreEqual("PROPERTY-2027-000042", number);
        Assert.IsTrue(PolicyNumberFormat.IsPolicyNumber(number, "LOB_PROPERTY", 2027));
    }

    [TestMethod]
    public void IsQuoteNumber_RejectsTheNumberOfAnotherLine()
    {
        Assert.IsFalse(PolicyNumberFormat.IsQuoteNumber("Q-AUTO-2026-000417", "LOB_PROPERTY"));
    }

    [TestMethod]
    public void IsPolicyNumber_RequiresTheYearOfTheBind()
    {
        Assert.IsFalse(PolicyNumberFormat.IsPolicyNumber("AUTO-2026-000417", "LOB_AUTO", 2027));
    }

    [TestMethod]
    public void IsPolicyNumber_RejectsAQuoteNumber()
    {
        Assert.IsFalse(PolicyNumberFormat.IsPolicyNumber("Q-AUTO-2026-000417", "LOB_AUTO"));
    }

    [TestMethod]
    public void IsQuoteNumber_RejectsASequenceOfAnotherLength()
    {
        Assert.IsFalse(PolicyNumberFormat.IsQuoteNumber("Q-AUTO-2026-417", "LOB_AUTO"));
    }

    [TestMethod]
    public void LineSegment_IsTheLineWithoutItsPrefix()
    {
        Assert.AreEqual("TRAVEL", PolicyNumberFormat.LineSegment("LOB_TRAVEL"));
    }
}
