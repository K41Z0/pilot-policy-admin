using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The change a reader is writing, and the one place the wizard asks about it (ARCHITECTURE.md §4.12).
/// </summary>
/// <remarks>
/// <para>
/// The session holds the policy as it was opened, the content the reader is editing and the changes declared
/// so far, and it republishes the premium of the change after every edit — a component renders the last state
/// and never prices one. It is a service of the user interface because the change is the state of the wizard,
/// not of a page: moving between steps must not lose it.
/// </para>
/// <para>
/// The edits themselves are built by <see cref="EndorsementEdits"/>, and every amount comes from
/// <see cref="PreviewEndorsement"/>: the wizard shows what the apply would write, because it is the same
/// evaluation without the write.
/// </para>
/// </remarks>
public sealed class EndorsementSession
{
    private readonly OpenPolicy _open;
    private readonly PreviewEndorsement _preview;
    private readonly ApplyEndorsement _apply;
    private readonly ILineCatalog _catalog;
    private readonly IClock _clock;

    private Guid? _loadedPolicyId;

    /// <summary>Creates the session over the use cases of the registry.</summary>
    public EndorsementSession(
        OpenPolicy open,
        PreviewEndorsement preview,
        ApplyEndorsement apply,
        ILineCatalog catalog,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(clock);

        _open = open;
        _preview = preview;
        _apply = apply;
        _catalog = catalog;
        _clock = clock;
    }

    /// <summary>Raised after every change of the policy, the edit or the premium.</summary>
    public event Action? Changed;

    /// <summary>The policy the change amends, as it was opened.</summary>
    public OpenedPolicy? Policy { get; private set; }

    /// <summary>The catalog version the policy is pinned to.</summary>
    public LineDefinition? Line { get; private set; }

    /// <summary>The content the reader is editing: the current version's, with the edits applied.</summary>
    public PolicyContent? Content { get; private set; }

    /// <summary>The kind of change the wizard is writing, or <see langword="null"/> before one is chosen.</summary>
    public EndorsementChangeType? ChangeType { get; private set; }

    /// <summary>The changes declared so far: what the endorsement will say it does.</summary>
    public IReadOnlyList<EndorsementItem> Items { get; private set; } = [];

    /// <summary>The premium and the version the change would produce, or <see langword="null"/>.</summary>
    public EndorsementPreview? Preview { get; private set; }

    /// <summary>The failure of the last read or preview, or <see langword="null"/> when it succeeded.</summary>
    public Error? Failure { get; private set; }

    /// <summary>The result of the applied change, once it is written.</summary>
    public OpenedPolicy? Applied { get; private set; }

    /// <summary>The currency of the amounts the wizard shows.</summary>
    public string Currency => Policy?.Aggregate.Policy.CurrencyCode ?? "EUR";

    /// <summary>Whether the policy can be endorsed at all: only an issued policy is amended.</summary>
    public bool CanEndorse => Policy?.Aggregate.Policy.Status == PolicyStatus.Issued;

    /// <summary>Whether a change is ready to be confirmed.</summary>
    public bool CanApply => Preview is not null && Items.Count > 0 && Failure is null;

    /// <summary>The content of the version the policy currently reads: the state an edit starts from.</summary>
    public PolicyContent? StoredContent => Policy?.CurrentVersion.Content;

    /// <summary>Opens the policy of the route and starts a change of it.</summary>
    /// <param name="policyId">The identity of the policy.</param>
    public async Task LoadAsync(Guid policyId)
    {
        if (_loadedPolicyId == policyId)
        {
            return;
        }

        _loadedPolicyId = policyId;
        Result<OpenedPolicy> opened = await _open.ExecuteAsync(policyId).ConfigureAwait(false);
        if (opened.IsFailure)
        {
            Policy = null;
            Failure = opened.Error;
            Changed?.Invoke();
            return;
        }

        Policy = opened.Value;
        Line = _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, Policy.Aggregate.Policy.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == Policy.Aggregate.Policy.CatalogVersion);

        Reset();

        if (Line is null)
        {
            Failure = Error.Of(
                RegistryRuleCodes.CatalogUnknown,
                $"No catalog version {Policy.Aggregate.Policy.CatalogVersion} of {Policy.Aggregate.Policy.LobCode} is registered.");
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Chooses the kind of change the wizard writes. A change of another kind starts from the version the
    /// policy reads: one endorsement is one kind of change, so the reader never wonders which of two edits a
    /// sentence belongs to.
    /// </summary>
    /// <param name="changeType">The kind of change.</param>
    public Task SelectChangeTypeAsync(EndorsementChangeType changeType)
    {
        if (ChangeType == changeType)
        {
            return Task.CompletedTask;
        }

        // A change of another kind starts from the version the policy reads: the edits of the kind before it
        // are not carried over, and neither is the kind itself until it is chosen again.
        Reset();
        ChangeType = changeType;
        Changed?.Invoke();
        return Task.CompletedTask;
    }

    /// <summary>Adds a coverage of the line or takes it out.</summary>
    /// <param name="coverageCode">The code of the coverage.</param>
    public Task ToggleCoverageAsync(string coverageCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(coverageCode);

        if (Content is not { } content || Line is not { } line)
        {
            return Task.CompletedTask;
        }

        bool held = content.Coverages.Any(coverage =>
            string.Equals(coverage.Code, coverageCode, StringComparison.Ordinal));

        if (held && !Stored(coverage => string.Equals(coverage.Code, coverageCode, StringComparison.Ordinal)))
        {
            // The coverage was added in this session: taking it out again is an undo, not a change.
            return RecordAsync(
                EndorsementEdits.RemoveCoverage(content, coverageCode),
                undo: true);
        }

        return RecordAsync(
            held
                ? EndorsementEdits.RemoveCoverage(content, coverageCode)
                : EndorsementEdits.AddCoverage(content, line, coverageCode, _clock.Now));
    }

    /// <summary>Chooses the limit set of a coverage.</summary>
    /// <param name="coverageId">The identity of the coverage.</param>
    /// <param name="limitSetKey">The key of the limit set of the catalog.</param>
    public Task ChangeLimitAsync(Guid coverageId, string limitSetKey) =>
        Content is { } content && Line is { } line
            ? RecordAsync(EndorsementEdits.ChangeLimit(content, line, coverageId, limitSetKey))
            : Task.CompletedTask;

    /// <summary>Chooses the deductible of a coverage, and of its group.</summary>
    /// <param name="coverageId">The identity of the coverage.</param>
    /// <param name="option">The option of the catalog.</param>
    public Task ChangeDeductibleAsync(Guid coverageId, DeductibleOption option) =>
        Content is { } content && Line is { } line
            ? RecordAsync(EndorsementEdits.ChangeDeductible(content, line, coverageId, option))
            : Task.CompletedTask;

    /// <summary>Adds a driver to the policy.</summary>
    /// <param name="driver">The party in the driver role.</param>
    public Task AddDriverAsync(Party driver) =>
        Content is { } content ? RecordAsync(EndorsementEdits.AddDriver(content, driver)) : Task.CompletedTask;

    /// <summary>Removes a driver from the policy.</summary>
    /// <param name="partyId">The identity of the party in the driver role.</param>
    public Task RemoveDriverAsync(Guid partyId)
    {
        if (Content is not { } content)
        {
            return Task.CompletedTask;
        }

        bool stored = StoredParty(partyId);
        return RecordAsync(EndorsementEdits.RemoveDriver(content, partyId), undo: !stored);
    }

    /// <summary>Replaces the details of an insured object.</summary>
    /// <param name="insuredObject">The object with the details the reader edited.</param>
    public Task ChangeObjectAsync(InsuredObject insuredObject) =>
        Content is { } content
            ? RecordAsync(EndorsementEdits.ChangeObject(content, insuredObject))
            : Task.CompletedTask;

    /// <summary>Writes the change as the next version and its transaction.</summary>
    /// <param name="reason">Why the policy is amended.</param>
    /// <param name="reasonText">The text of the reason, where the reason requires one.</param>
    /// <returns>The policy as it reads after the change, or the first reason it is refused.</returns>
    public async Task<Result<OpenedPolicy>> ApplyAsync(PolicyChangeReason reason, string? reasonText)
    {
        if (Policy is not { } policy || Content is not { } content || Items.Count == 0)
        {
            Error missing = Error.Of(RegistryRuleCodes.EndorsementEmpty, "The change holds nothing to apply.");
            Failure = missing;
            Changed?.Invoke();
            return Result.Failure<OpenedPolicy>(missing);
        }

        EndorsementRequest request = new()
        {
            Items = Items,
            Content = content,
            Reason = reason,
            ReasonText = reasonText,
            Description = RegistryJournalText.Endorsement(Items),
            CreatedBy = RegistryJournalText.Operator,
        };

        Result<OpenedPolicy> applied = await _apply
            .ExecuteAsync(policy.Aggregate.Policy.PolicyId, request)
            .ConfigureAwait(false);

        Failure = applied.Error;
        if (applied.IsSuccess)
        {
            // The change is written, so the wizard starts the next one from the version it just made: an edit
            // built on the content of the change before it would be a change of a policy that no longer reads
            // that way, and the aggregate would refuse it or write a version nobody asked for.
            Policy = applied.Value;
            Reset();
            Applied = applied.Value;
        }

        Changed?.Invoke();
        return applied;
    }

    /// <summary>The drivers the policy holds, removable ones first: a party of other roles keeps its place.</summary>
    /// <returns>The parties in the driver role.</returns>
    public IReadOnlyList<Party> Drivers() =>
        Content?.Parties.Where(party => party.Roles.HasFlag(PartyRoles.Driver)).ToList() ?? [];

    /// <summary>Whether an endorsement can take the driver role away from a party.</summary>
    /// <param name="party">The party.</param>
    /// <returns>True when the party holds no role but the driver one.</returns>
    public static bool CanRemoveDriver(Party party) => party.Roles == PartyRoles.Driver;

    /// <summary>The coverages of the policy that the catalog publishes limits for.</summary>
    /// <returns>The coverages whose limit can be chosen.</returns>
    public IReadOnlyList<Coverage> LimitedCoverages() =>
        [.. (Content?.Coverages ?? []).Where(coverage =>
            Line?.FindCoverage(coverage.Code)?.LimitSets.Count > 0)];

    /// <summary>The coverages of the policy that the catalog publishes deductibles for.</summary>
    /// <returns>The coverages whose deductible can be chosen.</returns>
    public IReadOnlyList<Coverage> DeductibleCoverages() =>
        [.. (Content?.Coverages ?? []).Where(coverage =>
            Line?.FindCoverage(coverage.Code)?.Deductibles.Count > 0)];

    /// <summary>Records an edit and republishes the premium of the change it makes.</summary>
    private async Task RecordAsync(Result<EndorsementEdit> edit, bool undo = false)
    {
        if (edit.IsFailure)
        {
            Failure = edit.Error;
            Changed?.Invoke();
            return;
        }

        EndorsementEdit value = edit.Value;
        Content = value.Content;

        // An item travels only while the change it declares is still true of the two contents: a reader who
        // undoes an edit in this wizard has made no change, and no journal entry says otherwise.
        Items = undo
            ? [.. Items.Where(item => item.TargetId != value.Item.TargetId || item.ChangeType != value.Item.ChangeType)]
            : ReplaceOrAdd(Items, value.Item);

        await RefreshPreviewAsync().ConfigureAwait(false);
    }

    /// <summary>Prices the change as the apply would, and republishes it.</summary>
    private async Task RefreshPreviewAsync()
    {
        Preview = null;

        if (Policy is not { } policy || Content is not { } content || Items.Count == 0)
        {
            Failure = null;
            Changed?.Invoke();
            return;
        }

        EndorsementRequest request = new()
        {
            Items = Items,
            Content = content,
            Description = RegistryJournalText.Endorsement(Items),
            CreatedBy = RegistryJournalText.Operator,
        };

        Result<EndorsementPreview> preview = await _preview
            .ExecuteAsync(policy.Aggregate.Policy.PolicyId, request)
            .ConfigureAwait(false);

        Preview = preview.IsSuccess ? preview.Value : null;
        Failure = preview.Error;
        Changed?.Invoke();
    }

    /// <summary>Returns the edit to the version the policy reads, with no kind of change chosen.</summary>
    private void Reset()
    {
        Content = Policy?.CurrentVersion.Content;
        ChangeType = null;
        Items = [];
        Preview = null;
        Applied = null;
        Failure = null;
    }

    /// <summary>Whether the stored version of the policy holds a coverage an edit names.</summary>
    private bool Stored(Func<Coverage, bool> predicate) =>
        StoredContent?.Coverages.Any(predicate) == true;

    /// <summary>Whether the stored version of the policy holds a party an edit names.</summary>
    private bool StoredParty(Guid partyId) =>
        StoredContent?.Parties.Any(party => party.PartyId == partyId) == true;

    /// <summary>The changes with the item of the same kind and target replaced, or with the item appended.</summary>
    private static IReadOnlyList<EndorsementItem> ReplaceOrAdd(
        IReadOnlyList<EndorsementItem> items,
        EndorsementItem item) =>
        [.. items.Where(candidate =>
                candidate.TargetId != item.TargetId || candidate.ChangeType != item.ChangeType),
            item];
}
