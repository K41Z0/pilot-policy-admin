using Microsoft.JSInterop;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// The browser's <c>localStorage</c>, in memory: the two calls the adapters make, over a dictionary that
/// survives the runtime that wrote it.
/// </summary>
/// <remarks>
/// <para>
/// The registry and the draft store are adapters of <c>localStorage</c>, so a test of what they keep needs a
/// storage that keeps something. bUnit's interop records a call but does not answer a later one with what an
/// earlier one stored, so the pair of them — <c>setItem</c> then <c>getItem</c> — cannot be exercised there.
/// This double is the browser, not the port: it holds strings, it answers the key that was set, and it
/// answers <see langword="null"/> for a key it does not hold, exactly as the real one does.
/// </para>
/// <para>
/// <see cref="Reopen"/> is the reload of the page: the items stay in the browser, the runtime that reached
/// them is new, and an adapter built over it has to read what the previous one wrote. That is the only way
/// to prove that a policy, its versions and its journal survive more than a click.
/// </para>
/// </remarks>
internal sealed class InMemoryLocalStorage : IJSInProcessRuntime
{
    private readonly Dictionary<string, string> _items;

    /// <summary>An empty storage, as a browser opens one for a site it has never seen.</summary>
    internal InMemoryLocalStorage()
        : this([])
    {
    }

    private InMemoryLocalStorage(Dictionary<string, string> items) => _items = items;

    /// <summary>The same storage after a reload of the page: the items it holds, and a new runtime.</summary>
    /// <returns>The storage a fresh session of the application would see.</returns>
    internal InMemoryLocalStorage Reopen() => new(_items);

    /// <summary>The keys the storage holds, for a test that asserts what was written.</summary>
    internal IReadOnlyCollection<string> Keys => _items.Keys;

    /// <summary>The value of a key, or <see langword="null"/>.</summary>
    /// <param name="key">The key.</param>
    internal string? this[string key]
    {
        get => _items.GetValueOrDefault(key);
        set
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(value);
            _items[key] = value;
        }
    }

    /// <inheritdoc />
    public TValue Invoke<TValue>(string identifier, params object?[]? args) =>
        (TValue)(object?)Call(identifier, args)!;

    /// <inheritdoc />
    public void InvokeVoid(string identifier, params object?[]? args) => Call(identifier, args);

    /// <inheritdoc />
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        ValueTask.FromResult((TValue)(object?)Call(identifier, args)!);

    /// <inheritdoc />
    public ValueTask<TValue> InvokeAsync<TValue>(
        string identifier,
        CancellationToken cancellationToken,
        object?[]? args)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult((TValue)(object?)Call(identifier, args)!);
    }

    /// <summary>The storage behind the two calls the adapters make, and nothing else.</summary>
    private string? Call(string identifier, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(args);

        switch (identifier)
        {
            case "localStorage.getItem":
                return _items.GetValueOrDefault((string)args[0]!);

            case "localStorage.setItem":
                _items[(string)args[0]!] = (string)args[1]!;
                return null;

            default:
                throw new InvalidOperationException(
                    $"The storage of the test answers localStorage.getItem and localStorage.setItem, not {identifier}.");
        }
    }
}
