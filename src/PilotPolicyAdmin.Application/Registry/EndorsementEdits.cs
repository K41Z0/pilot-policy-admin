using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// The content one edit produces, and the item that declares it (docs/phase2-domain.md §7.1).
/// </summary>
/// <remarks>
/// An endorsement carries a content, not a list of edits, so an edit is a function from the content the
/// policy has to the content it is to have, plus the sentence the journal will show for it. The aggregate
/// checks afterwards that the item follows from the two contents, which is what keeps a batch honest.
/// </remarks>
public sealed record EndorsementEdit
{
    /// <summary>The content the policy would have after this edit.</summary>
    public required PolicyContent Content { get; init; }

    /// <summary>The change, as the journal and the version history show it.</summary>
    public required EndorsementItem Item { get; init; }
}

/// <summary>
/// Turns a reader's edit of an issued policy into the resulting content and the item that declares it
/// (docs/phase2-domain.md §7.1, §7.3).
/// </summary>
/// <remarks>
/// <para>
/// This is the phase-2 counterpart of <c>SelectCoverage</c>: the only place where a choice of the catalog — a
/// limit set, a deductible option, a coverage code — becomes the limits, deductibles and coverages of a stored
/// version. A component offers what the catalog publishes and never invents an amount.
/// </para>
/// <para>
/// The identity of the contract is out of reach here: no edit renames the insured, changes the term or the
/// policy number, and a party that holds more than the driver role is not removed by an edit that speaks about
/// the driver role — the item model names a party, so a party that is also the named insured stays.
/// </para>
/// </remarks>
public static class EndorsementEdits
{
    /// <summary>Adds a coverage of the line, with the first limit set and deductible the catalog offers.</summary>
    /// <param name="content">The content the policy has.</param>
    /// <param name="line">The catalog version the policy is pinned to.</param>
    /// <param name="coverageCode">The code of the coverage to add.</param>
    /// <param name="at">The moment the coverage is selected.</param>
    /// <returns>The content with the coverage, or the first reason it cannot be added.</returns>
    /// <exception cref="ArgumentNullException">The content or the line is null.</exception>
    public static Result<EndorsementEdit> AddCoverage(
        PolicyContent content,
        LineDefinition line,
        string coverageCode,
        DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageCode);

        CoverageDefinition? definition = line.FindCoverage(coverageCode);
        if (definition is null)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                PolicyRuleCodes.CoverageUnknown,
                $"{coverageCode} is not a coverage of {line.Code} version {line.CatalogVersion}."));
        }

        if (content.Coverages.Any(coverage => string.Equals(coverage.Code, coverageCode, StringComparison.Ordinal)))
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                RegistryRuleCodes.EndorsementItemInvalid,
                $"The policy already holds the coverage {coverageCode}."));
        }

        Guid? objectId = null;
        if (definition.Scope == CoverageScope.PerObject)
        {
            if (content.Objects.Count == 0)
            {
                return Result.Failure<EndorsementEdit>(Error.Of(
                    PolicyRuleCodes.ObjectMissing,
                    $"The coverage {coverageCode} insures an object and the policy carries none."));
            }

            objectId = content.Objects[0].ObjectId;
        }

        LimitSet? limitSet = definition.LimitSets.Count == 0 ? null : definition.LimitSets[0];
        DeductibleOption? option = definition.Deductibles.Count == 0 ? null : definition.Deductibles[0];

        Coverage added = new()
        {
            CoverageId = Guid.NewGuid(),
            Code = definition.Code,
            NameSnapshot = definition.Label,
            Category = definition.Category,
            Scope = definition.Scope,
            ObjectId = objectId,
            Status = CoverageStatus.Active,
            SelectedAt = at,
            Limits = limitSet is null
                ? []
                : [.. limitSet.Limits.Select(entry => new Limit(entry.Scope, entry.Amount, entry.DerivedFrom))],
            Deductibles = option is null ? [] : [Deductible(option)],
        };

        PolicyContent resulting = content with { Coverages = [.. content.Coverages, added] };

        // A deductible of a group is chosen once for the policy (SelectCoverage carries it the same way): a
        // version whose coverages disagree about one group is refused by the phase-1 rules.
        if (option?.Group is { } group)
        {
            resulting = CarryGroup(resulting, line, group, option);
        }

        return Result.Success(new EndorsementEdit
        {
            Content = resulting,
            Item = Item(EndorsementChangeType.Coverage, EndorsementAction.Add, added.CoverageId,
                RegistryJournalText.CoverageAdded(definition.Code)),
        });
    }

    /// <summary>Takes a coverage out of the policy.</summary>
    /// <param name="content">The content the policy has.</param>
    /// <param name="coverageCode">The code of the coverage to remove.</param>
    /// <returns>The content without the coverage, or the first reason it cannot be removed.</returns>
    /// <exception cref="ArgumentNullException">The content is null.</exception>
    public static Result<EndorsementEdit> RemoveCoverage(PolicyContent content, string coverageCode)
    {
        ArgumentNullException.ThrowIfNull(content);

        Coverage? coverage = content.Coverages.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, coverageCode, StringComparison.Ordinal));
        if (coverage is null)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                PolicyRuleCodes.CoverageUnknown,
                $"The policy holds no coverage {coverageCode}."));
        }

        return Result.Success(new EndorsementEdit
        {
            Content = content with
            {
                Coverages = [.. content.Coverages.Where(candidate => candidate.CoverageId != coverage.CoverageId)],
            },
            Item = Item(EndorsementChangeType.Coverage, EndorsementAction.Remove, coverage.CoverageId,
                RegistryJournalText.CoverageRemoved(coverage.Code)),
        });
    }

    /// <summary>Replaces the limits of a coverage with the limits of a limit set of the catalog.</summary>
    /// <param name="content">The content the policy has.</param>
    /// <param name="line">The catalog version the policy is pinned to.</param>
    /// <param name="coverageId">The identity of the coverage whose limit changes.</param>
    /// <param name="limitSetKey">The key of the limit set of the catalog.</param>
    /// <returns>The content with the new limits, or the first reason they cannot be chosen.</returns>
    /// <exception cref="ArgumentNullException">The content or the line is null.</exception>
    public static Result<EndorsementEdit> ChangeLimit(
        PolicyContent content,
        LineDefinition line,
        Guid coverageId,
        string limitSetKey)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentException.ThrowIfNullOrWhiteSpace(limitSetKey);

        Result<(Coverage Coverage, CoverageDefinition Definition)> target = Target(content, line, coverageId);
        if (target.IsFailure)
        {
            return Result.Failure<EndorsementEdit>(target.Error!);
        }

        (Coverage coverage, CoverageDefinition definition) = target.Value;
        LimitSet? limitSet = definition.FindLimitSet(limitSetKey);
        if (limitSet is null)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                PolicyRuleCodes.CoverageLimitUnknown,
                $"{definition.Code} does not offer the limit set {limitSetKey}."));
        }

        Coverage changed = coverage with
        {
            Limits = [.. limitSet.Limits.Select(entry => new Limit(entry.Scope, entry.Amount, entry.DerivedFrom))],
        };

        return Result.Success(new EndorsementEdit
        {
            Content = Replace(content, changed),
            Item = Item(EndorsementChangeType.Limit, EndorsementAction.Modify, coverage.CoverageId,
                RegistryJournalText.LimitChanged(coverage.Code)),
        });
    }

    /// <summary>Chooses a deductible for a coverage, and for every coverage of its group.</summary>
    /// <param name="content">The content the policy has.</param>
    /// <param name="line">The catalog version the policy is pinned to.</param>
    /// <param name="coverageId">The identity of the coverage whose deductible changes.</param>
    /// <param name="option">The option of the catalog to choose.</param>
    /// <returns>The content with the new deductible, or the first reason it cannot be chosen.</returns>
    /// <exception cref="ArgumentNullException">The content, the line or the option is null.</exception>
    public static Result<EndorsementEdit> ChangeDeductible(
        PolicyContent content,
        LineDefinition line,
        Guid coverageId,
        DeductibleOption option)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(option);

        Result<(Coverage Coverage, CoverageDefinition Definition)> target = Target(content, line, coverageId);
        if (target.IsFailure)
        {
            return Result.Failure<EndorsementEdit>(target.Error!);
        }

        (Coverage coverage, CoverageDefinition definition) = target.Value;
        DeductibleOption? offered = definition.Deductibles.FirstOrDefault(candidate =>
            candidate.Type == option.Type
            && candidate.Amount == option.Amount
            && candidate.Basis == option.Basis
            && string.Equals(candidate.Group, option.Group, StringComparison.Ordinal));
        if (offered is null)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                PolicyRuleCodes.DeductibleUnknown,
                $"{definition.Code} does not offer a {option.Type} deductible of {option.Amount}."));
        }

        PolicyContent changed = Replace(content, coverage with { Deductibles = [Deductible(offered)] });
        PolicyContent resulting = offered.Group is { } group
            ? CarryGroup(changed, line, group, offered)
            : changed;

        return Result.Success(new EndorsementEdit
        {
            Content = resulting,
            Item = Item(EndorsementChangeType.Deductible, EndorsementAction.Modify, coverage.CoverageId,
                RegistryJournalText.DeductibleChanged(coverage.Code)),
        });
    }

    /// <summary>Adds a driver to the policy.</summary>
    /// <param name="content">The content the policy has.</param>
    /// <param name="driver">The party in the driver role.</param>
    /// <returns>The content with the driver, or the first reason it cannot be added.</returns>
    /// <exception cref="ArgumentNullException">The content or the driver is null.</exception>
    public static Result<EndorsementEdit> AddDriver(PolicyContent content, Party driver)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(driver);

        if (!driver.Roles.HasFlag(PartyRoles.Driver) || driver.Roles != PartyRoles.Driver)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                RegistryRuleCodes.EndorsementItemInvalid,
                "A driver added by an endorsement is a new party in the driver role."));
        }

        if (content.Parties.Any(party => party.PartyId == driver.PartyId))
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                RegistryRuleCodes.EndorsementItemInvalid,
                $"The party {driver.PartyId} is already on the policy."));
        }

        return Result.Success(new EndorsementEdit
        {
            Content = content with { Parties = [.. content.Parties, driver] },
            Item = Item(EndorsementChangeType.Driver, EndorsementAction.Add, driver.PartyId,
                RegistryJournalText.DriverAdded(driver.FullName ?? driver.PartyId.ToString("D"))),
        });
    }

    /// <summary>Removes a driver from the policy.</summary>
    /// <param name="content">The content the policy has.</param>
    /// <param name="partyId">The identity of the party in the driver role.</param>
    /// <returns>The content without the driver, or the first reason it cannot be removed.</returns>
    /// <remarks>
    /// The item model names a party, not a role (docs/phase2-domain.md §7.1): a party that is also the named
    /// insured or a joint insured keeps its place on the contract, so an endorsement cannot take the driver
    /// role away from it. Such a party is refused here rather than in a version nobody can explain.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The content is null.</exception>
    public static Result<EndorsementEdit> RemoveDriver(PolicyContent content, Guid partyId)
    {
        ArgumentNullException.ThrowIfNull(content);

        Party? driver = content.Parties.FirstOrDefault(party => party.PartyId == partyId);
        if (driver is null)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                PolicyRuleCodes.NotFound,
                $"The policy holds no party {partyId}."));
        }

        if (driver.Roles != PartyRoles.Driver)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                RegistryRuleCodes.EndorsementItemInvalid,
                $"The party {partyId} holds the roles {driver.Roles}; the change set removes a party, not one of its roles."));
        }

        return Result.Success(new EndorsementEdit
        {
            Content = content with
            {
                Parties = [.. content.Parties.Where(party => party.PartyId != partyId)],
                Answers = [.. content.Answers.Where(answer => !Names(answer, partyId))],
            },
            Item = Item(EndorsementChangeType.Driver, EndorsementAction.Remove, partyId,
                RegistryJournalText.DriverRemoved(driver.FullName ?? partyId.ToString("D"))),
        });
    }

    /// <summary>Replaces the details of an insured object.</summary>
    /// <param name="content">The content the policy has.</param>
    /// <param name="insuredObject">The object with the details the reader edited.</param>
    /// <returns>The content with the object, or the first reason it cannot be changed.</returns>
    /// <exception cref="ArgumentNullException">The content or the object is null.</exception>
    public static Result<EndorsementEdit> ChangeObject(PolicyContent content, InsuredObject insuredObject)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(insuredObject);

        InsuredObject? stored = content.Objects.FirstOrDefault(candidate =>
            candidate.ObjectId == insuredObject.ObjectId);
        if (stored is null)
        {
            return Result.Failure<EndorsementEdit>(Error.Of(
                PolicyRuleCodes.ObjectMissing,
                $"The policy insures no object {insuredObject.ObjectId}."));
        }

        return Result.Success(new EndorsementEdit
        {
            Content = content with
            {
                Objects = [.. content.Objects.Select(candidate =>
                    candidate.ObjectId == insuredObject.ObjectId ? insuredObject : candidate)],
            },
            Item = Item(EndorsementChangeType.InsuredObject, EndorsementAction.Modify, insuredObject.ObjectId,
                RegistryJournalText.ObjectChanged(insuredObject.ObjectType)),
        });
    }

    /// <summary>The coverage a change names, with the catalog definition it belongs to.</summary>
    private static Result<(Coverage Coverage, CoverageDefinition Definition)> Target(
        PolicyContent content,
        LineDefinition line,
        Guid coverageId)
    {
        Coverage? coverage = content.Coverages.FirstOrDefault(candidate => candidate.CoverageId == coverageId);
        if (coverage is null)
        {
            return Result.Failure<(Coverage, CoverageDefinition)>(Error.Of(
                PolicyRuleCodes.CoverageUnknown,
                $"The policy holds no coverage {coverageId}."));
        }

        CoverageDefinition? definition = line.FindCoverage(coverage.Code);
        return definition is null
            ? Result.Failure<(Coverage, CoverageDefinition)>(Error.Of(
                PolicyRuleCodes.CoverageUnknown,
                $"{coverage.Code} is not a coverage of {line.Code} version {line.CatalogVersion}."))
            : Result.Success((coverage, definition));
    }

    /// <summary>The content with one coverage replaced by its changed copy.</summary>
    private static PolicyContent Replace(PolicyContent content, Coverage changed) =>
        content with
        {
            Coverages = [.. content.Coverages.Select(candidate =>
                candidate.CoverageId == changed.CoverageId ? changed : candidate)],
        };

    /// <summary>Carries one deductible option to every coverage that offers the group of the option.</summary>
    private static PolicyContent CarryGroup(
        PolicyContent content,
        LineDefinition line,
        string group,
        DeductibleOption option)
    {
        List<Coverage> carried = [.. content.Coverages];
        for (int index = 0; index < carried.Count; index++)
        {
            Coverage coverage = carried[index];
            CoverageDefinition? definition = line.FindCoverage(coverage.Code);
            if (definition is null || definition.Deductibles.All(candidate => candidate.Group != group))
            {
                continue;
            }

            carried[index] = coverage with { Deductibles = [Deductible(option)] };
        }

        return content with { Coverages = carried };
    }

    /// <summary>The deductible a chosen option writes into a coverage.</summary>
    private static Deductible Deductible(DeductibleOption option) =>
        new(option.Type, option.Amount, option.Basis, option.Group);

    /// <summary>Whether an answer names a party, and is therefore no longer answerable without it.</summary>
    private static bool Names(UnderwritingAnswer answer, Guid partyId) => answer.Value switch
    {
        PartyReferenceValue reference => reference.PartyId == partyId,
        PartyListValue list => list.PartyIds.Contains(partyId),
        _ => false,
    };

    /// <summary>The change of one edit.</summary>
    private static EndorsementItem Item(
        EndorsementChangeType changeType,
        EndorsementAction action,
        Guid targetId,
        string description) => new()
        {
            ChangeType = changeType,
            Action = action,
            TargetId = targetId,
            Description = description,
        };
}
