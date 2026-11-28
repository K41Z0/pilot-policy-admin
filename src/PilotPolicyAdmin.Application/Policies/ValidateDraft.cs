using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// The findings of the policy rules on the draft at the status it is about to reach, or at its own
/// (docs/policy-rules.md).
/// </summary>
/// <remarks>
/// The wizard shows the findings step by step and a component never decides whether the draft is
/// acceptable (ARCHITECTURE.md §4.12), so this use case is the only place the rules are asked. The report is
/// a value of one validation and is not stored: the draft and the catalog decide it again on the next
/// change.
/// </remarks>
public sealed class ValidateDraft
{
    private readonly ILineCatalog _catalog;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the line is read from.</param>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    public ValidateDraft(ILineCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
    }

    /// <summary>Validates the draft for a status.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="stage">The status the draft is validated for; a draft that already went further is validated for its own.</param>
    /// <returns>The findings, or the reason no validation was possible.</returns>
    public Result<PolicyValidationReport> Execute(Policy draft, PolicyStatus stage)
    {
        ArgumentNullException.ThrowIfNull(draft);

        Result<LineDefinition> lineResult = DraftLine.Find(_catalog, draft);
        if (lineResult.IsFailure)
        {
            return Result.Failure<PolicyValidationReport>(lineResult.Error!);
        }

        // A bound or an issued policy cannot be validated for an earlier status — the moments it already
        // records would be read as a future — so the draft's own status wins: its findings are the ones that
        // went with the document it produced.
        PolicyStatus validatedFor = stage < draft.Status ? draft.Status : stage;

        return Result.Success(PolicyValidator.Validate(draft, lineResult.Value, validatedFor));
    }
}
