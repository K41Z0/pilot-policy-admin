using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Application.Abstractions;

/// <summary>
/// The line catalog: the lines of business the application can quote, as data (ARCHITECTURE.md §5.2).
/// </summary>
/// <remarks>
/// A port of the application layer, implemented by an adapter (ARCHITECTURE.md §3.4, §4.3). The line
/// catalog and the rating engine extend this contract; the skeleton keeps the lookup the wizard needs.
/// </remarks>
public interface ILineCatalog
{
    /// <summary>Every line this catalog offers, in catalog order.</summary>
    IReadOnlyList<LineDefinition> Lines { get; }
}
