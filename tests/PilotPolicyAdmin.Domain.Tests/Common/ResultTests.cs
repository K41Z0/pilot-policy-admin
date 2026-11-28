using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Domain.Tests.Common;

[TestClass]
public sealed class ResultTests
{
    [TestMethod]
    public void Success_CarriesItsValue()
    {
        Result<int> result = Result.Success(42);

        Assert.IsTrue(result.IsSuccess);
        Assert.IsFalse(result.IsFailure);
        Assert.IsNull(result.Error);
        Assert.AreEqual(42, result.Value);
    }

    [TestMethod]
    public void Failure_CarriesItsError()
    {
        Error error = Error.Of("policy.not_found", "There is no policy with that number.");

        Result<int> result = Result.Failure<int>(error);

        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.IsFailure);
        Assert.AreSame(error, result.Error);
    }

    [TestMethod]
    public void Failure_ReadingTheValue_Throws()
    {
        Result<int> result = Result.Failure<int>(Error.Of("policy.not_found", "There is no policy with that number."));

        Assert.ThrowsExactly<InvalidOperationException>(() => _ = result.Value);
    }

    [TestMethod]
    public void Failure_WithoutAnError_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Result.Failure<int>(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Result.Failure(null!));
    }

    [TestMethod]
    public void Success_WithoutAValue_ReportsNoError()
    {
        Result result = Result.Success();

        Assert.IsTrue(result.IsSuccess);
        Assert.IsNull(result.Error);
    }
}
