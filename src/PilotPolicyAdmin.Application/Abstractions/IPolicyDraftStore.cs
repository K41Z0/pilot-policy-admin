using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Application.Abstractions;

/// <summary>
/// The store of the policy documents: one document per policy, and the one the wizard is writing
/// (docs/policy-document.md §6, ARCHITECTURE.md §9).
/// </summary>
/// <remarks>
/// <para>
/// The unit of persistence is the document, not the draft: the store keeps the same JSON the reader
/// downloads, so there is one format to validate, one to hand to a backend and one to diff — and no second
/// serialization of the domain. An implementation is an adapter of this port, so the browser's
/// <c>localStorage</c> of the pilot is replaced by a backend client without the application knowing.
/// </para>
/// <para>
/// The members are synchronous because the pilot's storage is: <c>localStorage</c> answers in the same
/// browser turn, and the wizard calls a use case from an event handler that must see the result. A backend
/// adapter would keep the contract and read its cache.
/// </para>
/// </remarks>
public interface IPolicyDraftStore
{
    /// <summary>The policy of the current draft, or <see langword="null"/> when the store holds none.</summary>
    /// <returns>The identity, or the reason the store could not be read.</returns>
    Result<Guid?> ReadCurrentPolicyId();

    /// <summary>The document of a policy, or <see langword="null"/> when the store holds none.</summary>
    /// <param name="policyId">The policy.</param>
    /// <returns>The JSON of the document, or the reason the store could not be read.</returns>
    Result<string?> Read(Guid policyId);

    /// <summary>Stores the document of a policy and makes it the current draft.</summary>
    /// <param name="policyId">The policy the document describes.</param>
    /// <param name="documentJson">The JSON of the document.</param>
    /// <returns>Success, or the reason the document could not be stored.</returns>
    Result Save(Guid policyId, string documentJson);
}

/// <summary>The stable codes with which the store of the documents refuses a request.</summary>
public static class PolicyDraftStoreErrors
{
    /// <summary>The storage of the browser refused to read or write: it is blocked, full or unavailable.</summary>
    public const string Unavailable = "storage.unavailable";
}
