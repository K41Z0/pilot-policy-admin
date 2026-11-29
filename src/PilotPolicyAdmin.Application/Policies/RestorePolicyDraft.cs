using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Brings back the draft the store holds, so a reload of the page loses nothing
/// (docs/policy-document.md §6.7).
/// </summary>
/// <remarks>
/// The store keeps documents, so restoring a draft is importing the stored document: the same checks, the
/// same re-rating, the same refusal. A store that cannot be read, or a document that no longer imports,
/// is reported rather than silently dropped — a reader who lost a draft must know it.
/// </remarks>
public sealed class RestorePolicyDraft
{
    private readonly IPolicyDraftStore _store;
    private readonly ImportPolicyDocument _import;

    /// <summary>Creates the use case.</summary>
    /// <param name="store">The store of the documents.</param>
    /// <param name="import">The importer of a document.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public RestorePolicyDraft(IPolicyDraftStore store, ImportPolicyDocument import)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(import);

        _store = store;
        _import = import;
    }

    /// <summary>Reads the current document of the store and rebuilds its policy.</summary>
    /// <returns>
    /// The policy, <see langword="null"/> when the store holds no current document, or the reason the store
    /// or the document cannot be read.
    /// </returns>
    public Result<Policy?> Execute()
    {
        Result<Guid?> current = _store.ReadCurrentPolicyId();
        if (current.IsFailure)
        {
            return Result.Failure<Policy?>(current.Error!);
        }

        if (current.Value is not { } policyId)
        {
            return Result.Success<Policy?>(value: null);
        }

        Result<string?> stored = _store.Read(policyId);
        if (stored.IsFailure)
        {
            return Result.Failure<Policy?>(stored.Error!);
        }

        if (stored.Value is not { } documentJson)
        {
            return Result.Success<Policy?>(value: null);
        }

        Result<Policy> imported = _import.Execute(documentJson);
        return imported.IsFailure
            ? Result.Failure<Policy?>(imported.Error!)
            : Result.Success<Policy?>(imported.Value);
    }
}
