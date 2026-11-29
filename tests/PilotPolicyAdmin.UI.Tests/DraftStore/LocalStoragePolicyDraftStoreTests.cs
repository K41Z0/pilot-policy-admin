using Bunit;
using Microsoft.JSInterop;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Infrastructure.Mock.DraftStore;

namespace PilotPolicyAdmin.UI.Tests.DraftStore;

/// <summary>
/// The localStorage adapter of the draft store: the keys it writes, the values it reads back and the
/// failure of a storage the browser refuses (ARCHITECTURE.md §4.3, docs/policy-document.md §6.7).
/// </summary>
[TestClass]
public sealed class LocalStoragePolicyDraftStoreTests : UiTestContext
{
    private const string CurrentKey = "pilot-policy-admin.current-policy";

    [TestMethod]
    public void Save_WritesTheDocumentAndTheCurrentPolicy()
    {
        LocalStoragePolicyDraftStore store = Adapter();
        Guid policyId = Guid.NewGuid();

        Assert.IsTrue(store.Save(policyId, "{\"schemaVersion\":\"1.0\"}").IsSuccess);

        IReadOnlyList<JSRuntimeInvocation> calls = JSInterop.Invocations["localStorage.setItem"];
        Assert.HasCount(2, calls);
        Assert.AreEqual($"pilot-policy-admin.document.{policyId:D}", calls[0].Arguments[0]);
        Assert.AreEqual("{\"schemaVersion\":\"1.0\"}", calls[0].Arguments[1]);
        Assert.AreEqual(CurrentKey, calls[1].Arguments[0]);
        Assert.AreEqual(policyId.ToString("D"), calls[1].Arguments[1]);
    }

    [TestMethod]
    public void Read_ReturnsWhatTheStorageHolds()
    {
        Guid policyId = Guid.NewGuid();
        JSInterop.Setup<string>("localStorage.getItem", $"pilot-policy-admin.document.{policyId:D}")
            .SetResult("{\"schemaVersion\":\"1.0\"}");

        Result<string?> read = Adapter().Read(policyId);

        Assert.IsTrue(read.IsSuccess);
        Assert.AreEqual("{\"schemaVersion\":\"1.0\"}", read.Value);
    }

    [TestMethod]
    public void ReadCurrentPolicyId_NamesTheStoredPolicy()
    {
        Guid policyId = Guid.NewGuid();
        JSInterop.Setup<string>("localStorage.getItem", CurrentKey).SetResult(policyId.ToString("D"));

        Result<Guid?> current = Adapter().ReadCurrentPolicyId();

        Assert.IsTrue(current.IsSuccess);
        Assert.AreEqual<Guid?>(policyId, current.Value);
    }

    [TestMethod]
    public void AStorageTheBrowserRefuses_IsAFailureWithItsCode()
    {
        Guid policyId = Guid.NewGuid();
        JSInterop.Setup<string>("localStorage.getItem", $"pilot-policy-admin.document.{policyId:D}")
            .SetException(new JSException("The storage is blocked."));

        Result<string?> read = Adapter().Read(policyId);

        Assert.IsTrue(read.IsFailure);
        Assert.AreEqual(PolicyDraftStoreErrors.Unavailable, read.Error!.Code.Value);
    }

    /// <summary>The adapter over bUnit's JavaScript interop, which records every call it receives.</summary>
    private LocalStoragePolicyDraftStore Adapter() => new(JSInterop.JSRuntime);
}
