using Microsoft.JSInterop;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Infrastructure.Mock.DraftStore;

/// <summary>
/// The draft store of the pilot: the policy documents in the browser's <c>localStorage</c>, one entry per
/// policy and one entry naming the current draft (docs/policy-document.md §6.7).
/// </summary>
/// <remarks>
/// <para>
/// The adapter does nothing but read and write strings: the document is already the unit of persistence, so
/// there is nothing to serialize here and no rule to apply. The keys carry a stable prefix and the policy
/// id, so a stored document is found by the identity that travels in the document itself.
/// </para>
/// <para>
/// The calls are synchronous. The browser's storage answers in the same turn and the wizard asks for the
/// result of a change in the handler that made it, so the adapter uses the in-process runtime of
/// WebAssembly rather than promising a task the caller would have to await. A storage the browser refuses —
/// blocked cookies, a full quota, a private window — is a failure with a code, never an exception that
/// takes the page down.
/// </para>
/// </remarks>
public sealed class LocalStoragePolicyDraftStore : IPolicyDraftStore
{
    private const string CurrentKey = "pilot-policy-admin.current-policy";
    private const string DocumentPrefix = "pilot-policy-admin.document.";

    private readonly IJSInProcessRuntime _storage;

    /// <summary>Creates the adapter over the browser's storage.</summary>
    /// <param name="runtime">The JavaScript runtime of the WebAssembly host.</param>
    /// <exception cref="ArgumentNullException">The runtime is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The runtime cannot call JavaScript synchronously, which is a host that is not Blazor WebAssembly.
    /// </exception>
    public LocalStoragePolicyDraftStore(IJSRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        _storage = runtime as IJSInProcessRuntime ?? throw new InvalidOperationException(
            "The draft store writes the localStorage of the browser, which the in-process runtime of "
            + "WebAssembly provides and a server-side host does not.");
    }

    /// <inheritdoc />
    public Result<Guid?> ReadCurrentPolicyId()
    {
        try
        {
            string? value = _storage.Invoke<string?>("localStorage.getItem", CurrentKey);
            return Result.Success(Guid.TryParse(value, out Guid policyId) ? policyId : (Guid?)null);
        }
        catch (JSException exception)
        {
            return Unavailable<Guid?>(exception);
        }
    }

    /// <inheritdoc />
    public Result<string?> Read(Guid policyId)
    {
        if (policyId == Guid.Empty)
        {
            return Result.Failure<string?>(Error.Of(
                PolicyRuleCodes.IdentityInvalid,
                "A document is stored under a policy id, and the id is empty."));
        }

        try
        {
            return Result.Success(_storage.Invoke<string?>("localStorage.getItem", Key(policyId)));
        }
        catch (JSException exception)
        {
            return Unavailable<string?>(exception);
        }
    }

    /// <inheritdoc />
    public Result Save(Guid policyId, string documentJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentJson);
        if (policyId == Guid.Empty)
        {
            return Result.Failure(Error.Of(
                PolicyRuleCodes.IdentityInvalid,
                "A document is stored under a policy id, and the id is empty."));
        }

        try
        {
            _storage.InvokeVoid("localStorage.setItem", Key(policyId), documentJson);
            _storage.InvokeVoid("localStorage.setItem", CurrentKey, policyId.ToString("D"));
            return Result.Success();
        }
        catch (JSException exception)
        {
            return Result.Failure(Unavailable(exception));
        }
    }

    /// <summary>The storage key of a document.</summary>
    private static string Key(Guid policyId) => DocumentPrefix + policyId.ToString("D");

    /// <summary>The failure of a storage the browser refused.</summary>
    private static Error Unavailable(Exception exception) =>
        Error.Of(PolicyDraftStoreErrors.Unavailable, exception.Message);

    /// <summary>The failure of a storage the browser refused, as a result of a value.</summary>
    private static Result<T> Unavailable<T>(Exception exception) => Result.Failure<T>(Unavailable(exception));
}
