using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// The line of the draft, as the catalog version the draft records (ARCHITECTURE.md §5.2).
/// </summary>
/// <remarks>
/// Every use case of the draft asks the same question — which catalog entry prices this policy — and
/// every one of them must fail the same way when the catalog no longer carries the version. One helper
/// keeps that answer in one place instead of five.
/// </remarks>
internal static class DraftLine
{
    /// <summary>The catalog entry of the draft, or <see cref="RatingErrors.CatalogUnknown"/>.</summary>
    /// <param name="catalog">The line catalog.</param>
    /// <param name="draft">The draft whose line and catalog version are looked up.</param>
    internal static Result<LineDefinition> Find(ILineCatalog catalog, Policy draft)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(draft);

        LineDefinition? line = catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, draft.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == draft.CatalogVersion);

        return line is null
            ? Result.Failure<LineDefinition>(Error.Of(
                RatingErrors.CatalogUnknown,
                $"No catalog version {draft.CatalogVersion} of {draft.LobCode} is registered."))
            : Result.Success(line);
    }
}
