using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;

/// <summary>
/// The three pilot lines, held as typed configuration (ARCHITECTURE.md §5.2). The skeleton ships the
/// catalog entry point; the coverages, factors and questions of each line arrive with the line slices.
/// </summary>
public sealed class LineCatalog : ILineCatalog
{
    private static readonly LineDefinition[] ConfiguredLines = [];

    /// <inheritdoc />
    public IReadOnlyList<LineDefinition> Lines => ConfiguredLines;
}
