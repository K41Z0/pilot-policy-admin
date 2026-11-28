namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>
/// One line of business as data: the coverages with their rates, exposure bases, limit sets and
/// deductible options, the factors, and the underwriting questions (ARCHITECTURE.md §5.1, §5.2).
/// </summary>
/// <param name="Code">The line code, for example <c>LOB_AUTO</c>.</param>
/// <remarks>
/// The skeleton carries the identity of a line only. Coverages, factors and questions arrive with the
/// line catalog, and they extend this type rather than replace it.
/// </remarks>
public sealed record LineDefinition(string Code);
