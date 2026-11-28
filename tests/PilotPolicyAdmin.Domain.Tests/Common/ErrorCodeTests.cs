using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Domain.Tests.Common;

[TestClass]
public sealed class ErrorCodeTests
{
    [TestMethod]
    public void Create_KeepsTheCode()
    {
        ErrorCode code = ErrorCode.Create("rating.config_invalid");

        Assert.AreEqual("rating.config_invalid", code.Value);
        Assert.AreEqual("rating.config_invalid", code.ToString());
    }

    [TestMethod]
    public void Create_TwiceWithTheSameValue_ProducesEqualCodes()
    {
        Assert.AreEqual(ErrorCode.Create("policy.not_found"), ErrorCode.Create("policy.not_found"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("\t")]
    public void Create_WithABlankCode_Throws(string value)
    {
        Assert.ThrowsExactly<ArgumentException>(() => _ = ErrorCode.Create(value));
    }

    [TestMethod]
    public void Create_WithNoCodeAtAll_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = ErrorCode.Create(null!));
    }
}
