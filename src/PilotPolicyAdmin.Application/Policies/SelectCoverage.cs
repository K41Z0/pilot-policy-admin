using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Selects a coverage of the draft with its limit set and its deductible, changes them, or takes the
/// coverage out (ARCHITECTURE.md §4.7, docs/policy-rules.md §3).
/// </summary>
/// <remarks>
/// <para>
/// The wizard offers what the catalog publishes; this use case turns that choice into the draft's value:
/// the limits of the chosen set with the amounts the object supplies, the deductible of the chosen option,
/// and the object the coverage applies to. It is the only place where a catalog limit set becomes a
/// policy's limits, which keeps a component from inventing an amount.
/// </para>
/// <para>
/// A deductible of a group is chosen once for the policy: the homeowners base deductible applies to A, B, C
/// and D alike, and the engine refuses a pair of different choices. Choosing an option of a group here
/// therefore carries it to every selected coverage that offers the same group, so the wizard cannot build a
/// draft the engine will refuse.
/// </para>
/// </remarks>
public sealed class SelectCoverage
{
    private readonly ILineCatalog _catalog;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the coverage and its options are read from.</param>
    /// <param name="clock">The clock the moment of the selection comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public SelectCoverage(ILineCatalog catalog, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(clock);

        _catalog = catalog;
        _clock = clock;
    }

    /// <summary>Applies a choice about one coverage of the line.</summary>
    /// <param name="draft">The draft.</param>
    /// <param name="coverageCode">The code of the coverage in the catalog version of the draft.</param>
    /// <param name="limitSetKey">The limit set to select, where the coverage publishes sets.</param>
    /// <param name="deductible">The deductible option to select, where the coverage offers deductibles.</param>
    /// <param name="selected">Whether the coverage is part of the policy.</param>
    /// <returns>Success, or the first reason the choice cannot be applied.</returns>
    public Result Execute(
        Policy draft,
        string coverageCode,
        string? limitSetKey,
        DeductibleOption? deductible,
        bool selected)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageCode);

        Result<LineDefinition> lineResult = DraftLine.Find(_catalog, draft);
        if (lineResult.IsFailure)
        {
            return Result.Failure(lineResult.Error!);
        }

        LineDefinition line = lineResult.Value;
        CoverageDefinition? definition = line.FindCoverage(coverageCode);
        if (definition is null)
        {
            return Result.Failure(Error.Of(
                PolicyRuleCodes.CoverageUnknown,
                $"{coverageCode} is not a coverage of {line.Code} version {line.CatalogVersion}."));
        }

        Coverage? chosen = draft.Coverages.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, coverageCode, StringComparison.Ordinal));

        if (!selected)
        {
            return chosen is null || chosen.Status == CoverageStatus.Removed
                ? Result.Success()
                : draft.RemoveCoverage(chosen.CoverageId, _clock.Now);
        }

        Result<LimitSet?> limitSetResult = ChosenLimitSet(definition, limitSetKey);
        if (limitSetResult.IsFailure)
        {
            return Result.Failure(limitSetResult.Error!);
        }

        Result<DeductibleOption?> optionResult = ChosenDeductible(definition, deductible);
        if (optionResult.IsFailure)
        {
            return Result.Failure(optionResult.Error!);
        }

        Guid? objectId = null;
        if (definition.Scope == CoverageScope.PerObject)
        {
            if (draft.Objects.Count == 0)
            {
                return Result.Failure(Error.Of(
                    PolicyRuleCodes.ObjectMissing,
                    $"The coverage {coverageCode} insures an object and the draft carries none."));
            }

            objectId = draft.Objects[0].ObjectId;
        }

        LimitSet? limitSet = limitSetResult.Value;
        DeductibleOption? option = optionResult.Value;

        Coverage coverage = new()
        {
            CoverageId = chosen?.CoverageId ?? Guid.NewGuid(),
            Code = definition.Code,
            NameSnapshot = definition.Label,
            Category = definition.Category,
            Scope = definition.Scope,
            ObjectId = objectId,
            Status = CoverageStatus.Active,
            SelectedAt = _clock.Now,
            Limits = limitSet is null
                ? []
                : [.. limitSet.Limits.Select(entry => new Limit(entry.Scope, entry.Amount, entry.DerivedFrom))],
            Deductibles = option is null
                ? []
                : [new Deductible(option.Type, option.Amount, option.Basis, option.Group)],
        };

        Result saved = draft.SetCoverage(coverage, _clock.Now);
        if (saved.IsFailure)
        {
            return saved;
        }

        if (option?.Group is { } group)
        {
            Result carried = CarryGroupDeductible(draft, line, group, option);
            if (carried.IsFailure)
            {
                return carried;
            }
        }

        draft.ResolveLimits();
        return Result.Success();
    }

    /// <summary>The chosen limit set, or a failure naming why there is none.</summary>
    private static Result<LimitSet?> ChosenLimitSet(CoverageDefinition definition, string? limitSetKey)
    {
        if (definition.LimitSets.Count == 0)
        {
            return Result.Success<LimitSet?>(value: null);
        }

        if (limitSetKey is null)
        {
            return Result.Failure<LimitSet?>(Error.Of(
                PolicyRuleCodes.CoverageLimitUnknown,
                $"{definition.Code} publishes limit sets and none is selected."));
        }

        LimitSet? limitSet = definition.FindLimitSet(limitSetKey);
        return limitSet is null
            ? Result.Failure<LimitSet?>(Error.Of(
                PolicyRuleCodes.CoverageLimitUnknown,
                $"{definition.Code} does not offer the limit set {limitSetKey}."))
            : Result.Success<LimitSet?>(limitSet);
    }

    /// <summary>The chosen deductible, or a failure naming why there is none.</summary>
    private static Result<DeductibleOption?> ChosenDeductible(CoverageDefinition definition, DeductibleOption? deductible)
    {
        if (definition.Deductibles.Count == 0)
        {
            return deductible is null
                ? Result.Success<DeductibleOption?>(value: null)
                : Result.Failure<DeductibleOption?>(Error.Of(
                    PolicyRuleCodes.DeductibleUnknown,
                    $"{definition.Code} offers no deductible."));
        }

        if (deductible is null)
        {
            return Result.Failure<DeductibleOption?>(Error.Of(
                PolicyRuleCodes.DeductibleUnknown,
                $"{definition.Code} offers deductibles and none is selected."));
        }

        DeductibleOption? option = definition.Deductibles.FirstOrDefault(candidate => IsSameOption(candidate, deductible));
        return option is null
            ? Result.Failure<DeductibleOption?>(Error.Of(
                PolicyRuleCodes.DeductibleUnknown,
                $"{definition.Code} does not offer a {deductible.Type} deductible of {deductible.Amount}."))
            : Result.Success<DeductibleOption?>(option);
    }

    /// <summary>Carries the deductible of a group to every selected coverage that offers the group.</summary>
    private Result CarryGroupDeductible(Policy draft, LineDefinition line, string group, DeductibleOption option)
    {
        foreach (Coverage coverage in draft.ActiveCoverages)
        {
            CoverageDefinition? definition = line.FindCoverage(coverage.Code);
            if (definition is null || definition.Deductibles.All(candidate => !IsGroup(candidate, group)))
            {
                continue;
            }

            if (coverage.Deductibles.Count == 1
                && coverage.Deductibles[0].Type == option.Type
                && coverage.Deductibles[0].Amount == option.Amount
                && coverage.Deductibles[0].Basis == option.Basis)
            {
                continue;
            }

            Result saved = draft.SetCoverage(
                coverage with { Deductibles = [new Deductible(option.Type, option.Amount, option.Basis, option.Group)] },
                _clock.Now);
            if (saved.IsFailure)
            {
                return saved;
            }
        }

        return Result.Success();
    }

    /// <summary>Whether two deductible options are the same option of the catalog.</summary>
    private static bool IsSameOption(DeductibleOption candidate, DeductibleOption chosen) =>
        IsGroup(candidate, chosen.Group)
        && candidate.Type == chosen.Type
        && candidate.Amount == chosen.Amount
        && candidate.Basis == chosen.Basis;

    /// <summary>Whether an option belongs to the group, or both belong to no group.</summary>
    private static bool IsGroup(DeductibleOption option, string? group) =>
        string.Equals(option.Group, group, StringComparison.Ordinal);
}
