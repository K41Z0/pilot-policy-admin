using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;

/// <summary>
/// The three pilot lines, held as typed configuration (ARCHITECTURE.md §5.2). The skeleton shipped the
/// entry point; each line slice adds its own configuration file and one entry here.
/// </summary>
public sealed class LineCatalog : ILineCatalog
{
    private static readonly LineDefinition[] ConfiguredLines =
    [
        AutoLine.Definition,
        PropertyLine.Definition,
        TravelLine.Definition,
    ];

    /// <inheritdoc />
    public IReadOnlyList<LineDefinition> Lines => ConfiguredLines;
}
