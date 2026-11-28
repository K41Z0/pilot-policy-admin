using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.UI.Tests;

/// <summary>
/// The draft store of a test: the documents of the port held in memory (ARCHITECTURE.md §4.5).
/// </summary>
/// <remarks>
/// The user interface tests exercise the wizard and its pages, not the browser's storage, so they replace
/// the localStorage adapter with a store of the same port. The adapter itself is tested against bUnit's
/// JavaScript interop, where its calls and their arguments are visible.
/// </remarks>
internal sealed class InMemoryPolicyDraftStore : IPolicyDraftStore
{
    private readonly Dictionary<Guid, string> _documents = [];
    private Guid? _current;

    /// <summary>The number of documents the store holds.</summary>
    internal int Count => _documents.Count;

    /// <summary>The current document of the store, or <see langword="null"/>.</summary>
    internal string? CurrentDocument => _current is { } policyId ? Document(policyId) : null;

    /// <summary>The document of a policy, or <see langword="null"/>.</summary>
    internal string? Document(Guid policyId) =>
        _documents.TryGetValue(policyId, out string? document) ? document : null;

    /// <summary>Stores a document as the current one, as a previous run of the application would have.</summary>
    internal void Put(Guid policyId, string documentJson)
    {
        _documents[policyId] = documentJson;
        _current = policyId;
    }

    /// <inheritdoc />
    public Result<Guid?> ReadCurrentPolicyId() => Result.Success(_current);

    /// <inheritdoc />
    public Result<string?> Read(Guid policyId) => Result.Success(Document(policyId));

    /// <inheritdoc />
    public Result Save(Guid policyId, string documentJson)
    {
        Put(policyId, documentJson);
        return Result.Success();
    }
}
