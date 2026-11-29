using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The draft the wizard is filling, and the one place a component asks about it.
/// </summary>
/// <remarks>
/// <para>
/// The session holds the draft of the run, calls the use cases, and republishes the premium and the findings
/// after every change, so a component renders the last state and never computes one (ARCHITECTURE.md §4.12).
/// It is a service of the user interface because the draft is the state of the wizard, not of a page: moving
/// between steps must not lose it.
/// </para>
/// <para>
/// The draft lives in memory for the length of the run and is written to the draft store as a document
/// every time it has one (docs/policy-document.md §5, §6.7): a reload of the page brings back the last
/// complete step, and a file a reader loads replaces the draft it names.
/// </para>
/// </remarks>
public sealed class WizardSession
{
    private bool _restored;
    private readonly ILineCatalog _catalog;
    private readonly IClock _clock;
    private readonly StartPolicyDraft _start;
    private readonly SaveParty _saveParty;
    private readonly RemoveParty _removeParty;
    private readonly SaveInsuredObject _saveObject;
    private readonly SetPolicyForm _setForm;
    private readonly SelectCoverage _selectCoverage;
    private readonly AnswerQuestion _answerQuestion;
    private readonly RateDraft _rateDraft;
    private readonly ValidateDraft _validateDraft;
    private readonly BindPolicy _bindPolicy;
    private readonly IssuePolicy _issuePolicy;
    private readonly RegisterIssuedPolicy _registerPolicy;
    private readonly SavePolicyDraft _saveDraft;
    private readonly ImportPolicyDocument _importDocument;
    private readonly RestorePolicyDraft _restoreDraft;

    /// <summary>Creates the session over the use cases of the draft lifecycle.</summary>
    public WizardSession(
        ILineCatalog catalog,
        IClock clock,
        StartPolicyDraft start,
        SaveParty saveParty,
        RemoveParty removeParty,
        SaveInsuredObject saveObject,
        SetPolicyForm setForm,
        SelectCoverage selectCoverage,
        AnswerQuestion answerQuestion,
        RateDraft rateDraft,
        ValidateDraft validateDraft,
        BindPolicy bindPolicy,
        IssuePolicy issuePolicy,
        RegisterIssuedPolicy registerPolicy,
        SavePolicyDraft saveDraft,
        ImportPolicyDocument importDocument,
        RestorePolicyDraft restoreDraft)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(saveParty);
        ArgumentNullException.ThrowIfNull(removeParty);
        ArgumentNullException.ThrowIfNull(saveObject);
        ArgumentNullException.ThrowIfNull(setForm);
        ArgumentNullException.ThrowIfNull(selectCoverage);
        ArgumentNullException.ThrowIfNull(answerQuestion);
        ArgumentNullException.ThrowIfNull(rateDraft);
        ArgumentNullException.ThrowIfNull(validateDraft);
        ArgumentNullException.ThrowIfNull(bindPolicy);
        ArgumentNullException.ThrowIfNull(issuePolicy);
        ArgumentNullException.ThrowIfNull(registerPolicy);
        ArgumentNullException.ThrowIfNull(saveDraft);
        ArgumentNullException.ThrowIfNull(importDocument);
        ArgumentNullException.ThrowIfNull(restoreDraft);

        _catalog = catalog;
        _clock = clock;
        _start = start;
        _saveParty = saveParty;
        _removeParty = removeParty;
        _saveObject = saveObject;
        _setForm = setForm;
        _selectCoverage = selectCoverage;
        _answerQuestion = answerQuestion;
        _rateDraft = rateDraft;
        _validateDraft = validateDraft;
        _bindPolicy = bindPolicy;
        _issuePolicy = issuePolicy;
        _registerPolicy = registerPolicy;
        _saveDraft = saveDraft;
        _importDocument = importDocument;
        _restoreDraft = restoreDraft;
    }

    /// <summary>Raised after every change of the draft, the premium or the findings.</summary>
    public event Action? Changed;

    /// <summary>The draft of the run, or <see langword="null"/> before a line was chosen.</summary>
    public Policy? Draft { get; private set; }

    /// <summary>The catalog version of the draft.</summary>
    public LineDefinition? Line { get; private set; }

    /// <summary>The premium of the current selections, or <see langword="null"/> while they cannot be priced.</summary>
    public PremiumSnapshot? Premium { get; private set; }

    /// <summary>The findings of the policy rules at the status the draft is about to reach.</summary>
    public PolicyValidationReport? Report { get; private set; }

    /// <summary>The failure of the last operation, or <see langword="null"/> when it succeeded.</summary>
    public Error? Failure { get; private set; }

    /// <summary>
    /// Why the premium is not available, when the selections cannot be priced: a source the draft is still
    /// missing, or a limit the catalog does not offer.
    /// </summary>
    public Error? PremiumFailure { get; private set; }

    /// <summary>The currency of the line, for the amounts the components show.</summary>
    public string Currency => Line?.Currency ?? "EUR";

    /// <summary>
    /// Starts a quote of a line unless the session already holds one of that line: a reader who moves between
    /// steps keeps the draft, and a reader who chooses another line gets a new one.
    /// </summary>
    /// <param name="lobCode">The line code, for example <c>LOB_AUTO</c>.</param>
    /// <returns>Success, or the reason the quote cannot be created.</returns>
    public Result Start(string lobCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lobCode);

        if (Draft is not null && string.Equals(Draft.LobCode, lobCode, StringComparison.Ordinal))
        {
            return Result.Success();
        }

        LineDefinition? line = _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, lobCode, StringComparison.Ordinal));
        if (line is null)
        {
            Failure = Error.Of(RatingErrors.CatalogUnknown, $"No line {lobCode} is registered.");
            return Result.Failure(Failure);
        }

        DateOnly today = _clock.Today;
        DateOnly expiration = line.SubjectType == InsuredObjectType.Trip ? today.AddDays(1) : today.AddYears(1);

        Result<Policy> created = _start.Execute(lobCode, today, expiration);
        if (created.IsFailure)
        {
            Failure = created.Error;
            return Result.Failure(created.Error!);
        }

        Draft = created.Value;
        Line = line;
        Premium = null;
        Report = null;
        Failure = null;
        Refresh();
        return Result.Success();
    }

    /// <summary>
    /// Brings back the draft the store holds, once per session (docs/policy-document.md §6.7). A session
    /// that is opened after a reload restores the last document that was written; a session where the store
    /// holds nothing stays empty.
    /// </summary>
    /// <returns>Success, or the reason the stored document cannot be read.</returns>
    public Result Restore()
    {
        if (_restored)
        {
            return Result.Success();
        }

        _restored = true;

        Result<Policy?> stored = _restoreDraft.Execute();
        if (stored.IsFailure)
        {
            Failure = stored.Error;
            Changed?.Invoke();
            return Result.Failure(stored.Error!);
        }

        return stored.Value is { } draft ? Adopt(draft, persist: false) : Result.Success();
    }

    /// <summary>
    /// Replaces the draft with the policy of a document a reader loaded (docs/policy-document.md §6). The
    /// document is imported before the session changes, so a file that is not a policy leaves the draft as
    /// it was and reports why.
    /// </summary>
    /// <param name="documentJson">The text of the file.</param>
    /// <returns>Success, or the reason the document is not a policy of this application.</returns>
    public Result Import(string documentJson)
    {
        ArgumentNullException.ThrowIfNull(documentJson);

        Result<Policy> imported = _importDocument.Execute(documentJson);
        if (imported.IsFailure)
        {
            Failure = imported.Error;
            Changed?.Invoke();
            return Result.Failure(imported.Error!);
        }

        return Adopt(imported.Value, persist: true);
    }

    /// <summary>The name of the file a reader downloads the document under (docs/policy-document.md §5).</summary>
    public string? DocumentFileName() => Draft switch
    {
        null => null,
        { PolicyNumber: { } policyNumber } => $"{policyNumber}.json",
        { } quote => $"{quote.PolicyId:D}.json",
    };

    /// <summary>Saves the party of the draft.</summary>
    /// <param name="party">The party and the roles it holds.</param>
    public Result SaveParty(Party party) => Apply(() => _saveParty.Execute(Draft!, party));

    /// <summary>Takes the party out of the draft.</summary>
    /// <param name="partyId">The identity of the party.</param>
    /// <remarks>
    /// A party the wizard created is a record of the draft, not an entry of the object that names it: removing
    /// the traveller from the trip while the party stays behind leaves a party no step shows and the rules still
    /// check, so the two changes belong together (docs/policy-rules.md §3, parties).
    /// </remarks>
    public Result RemoveParty(Guid partyId) => Apply(() => _removeParty.Execute(Draft!, partyId));

    /// <summary>Saves the insured object of the draft.</summary>
    /// <param name="insuredObject">The object with the details of its kind.</param>
    public Result SaveObject(InsuredObject insuredObject) => Apply(() => _saveObject.Execute(Draft!, insuredObject));

    /// <summary>Sets the policy form of a homeowners policy.</summary>
    /// <param name="form">The form.</param>
    public Result SetForm(PolicyForm form) => Apply(() => _setForm.Execute(Draft!, form));

    /// <summary>Selects a coverage, changes its limit set or its deductible, or takes it out.</summary>
    /// <param name="coverageCode">The coverage code.</param>
    /// <param name="limitSetKey">The limit set to select.</param>
    /// <param name="deductible">The deductible option to select.</param>
    /// <param name="selected">Whether the coverage is part of the policy.</param>
    public Result SelectCoverage(string coverageCode, string? limitSetKey, DeductibleOption? deductible, bool selected) =>
        Apply(() => _selectCoverage.Execute(Draft!, coverageCode, limitSetKey, deductible, selected));

    /// <summary>Records the answer to an underwriting question.</summary>
    /// <param name="questionCode">The question code.</param>
    /// <param name="value">The answer.</param>
    public Result Answer(string questionCode, UnderwritingValue value) =>
        Apply(() => _answerQuestion.Execute(Draft!, questionCode, value));

    /// <summary>Binds the quote.</summary>
    public Result Bind() => Apply(() => _bindPolicy.Execute(Draft!));

    /// <summary>
    /// Issues the bound policy and registers it in the registry: an issued policy is a record of the registry,
    /// and this is the only way one enters (docs/phase2-domain.md §4.1, §10.3).
    /// </summary>
    /// <remarks>
    /// The two steps are one operation from the reader's side. A draft that is issued but not registered is a
    /// contract the registry does not hold, so a refused registration is reported as the failure of the issue:
    /// the number the draft was given stays on the page, and the message says why the registry does not carry
    /// it. Whatever the storage refuses is the storage's answer and not a silent loss.
    /// </remarks>
    /// <returns>Success, or the first reason the policy was not issued or not registered.</returns>
    public async ValueTask<Result> IssueAsync()
    {
        if (Draft is null || Line is null)
        {
            Error missing = Error.Of("policy.not_found", "The session holds no draft.");
            Failure = missing;
            return Result.Failure(missing);
        }

        Result issued = _issuePolicy.Execute(Draft);
        if (issued.IsFailure)
        {
            Failure = issued.Error;
            Refresh();
            return issued;
        }

        Result<IssuedPolicy> registered = await _registerPolicy
            .ExecuteAsync(Draft, RegistryJournalText.NewBusiness, RegistryJournalText.Operator)
            .ConfigureAwait(false);
        Failure = registered.Error;
        Refresh();

        return registered.IsFailure ? Result.Failure(registered.Error!) : Result.Success();
    }

    /// <summary>The document of the draft, or <see langword="null"/> while it cannot be produced.</summary>
    public PolicyDocument? Document()
    {
        if (Draft is null || Line is null || Premium is null)
        {
            return null;
        }

        return PolicyDocumentBuilder.Build(Draft, Line, Premium, Report);
    }

    /// <summary>The JSON of the document of the draft, or <see langword="null"/> while it cannot be produced.</summary>
    public string? DocumentJson() => Document() is { } document ? PolicyDocumentJson.Serialize(document) : null;

    /// <summary>Whether the draft is complete enough for its document to be shown.</summary>
    public bool CanShowDocument => Draft is not null && Report is { IsValid: true };

    /// <summary>The premium row of a coverage, for the card that shows it.</summary>
    /// <param name="coverageCode">The coverage code.</param>
    public PremiumRow? RowOf(string coverageCode) =>
        Premium?.Rows.FirstOrDefault(row => string.Equals(row.CoverageCode, coverageCode, StringComparison.Ordinal));

    /// <summary>Applies a change of the draft and republishes the premium and the findings.</summary>
    private Result Apply(Func<Result> operation)
    {
        if (Draft is null || Line is null)
        {
            Failure = Error.Of("policy.not_found", "The session holds no draft.");
            return Result.Failure(Failure);
        }

        Result result = operation();
        Failure = result.IsFailure ? result.Error : null;
        Refresh();
        return result;
    }

    /// <summary>Makes a draft read from a document the draft of the session.</summary>
    private Result Adopt(Policy draft, bool persist)
    {
        LineDefinition? line = _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, draft.LobCode, StringComparison.Ordinal)
            && candidate.CatalogVersion == draft.CatalogVersion);
        if (line is null)
        {
            Failure = Error.Of(
                RatingErrors.CatalogUnknown,
                $"No catalog version {draft.CatalogVersion} of {draft.LobCode} is registered.");
            Changed?.Invoke();
            return Result.Failure(Failure);
        }

        Draft = draft;
        Line = line;
        Premium = null;
        Report = null;
        Failure = null;
        Refresh(persist);
        return Result.Success();
    }

    /// <summary>Recomputes the premium and the findings, stores the document and tells the components.</summary>
    /// <param name="persist">Whether the document of this state is written to the draft store.</param>
    private void Refresh(bool persist = true)
    {
        if (Draft is null)
        {
            Premium = null;
            PremiumFailure = null;
            Report = null;
        }
        else
        {
            Result<PremiumSnapshot> premium = _rateDraft.Execute(Draft);
            Premium = premium.IsSuccess ? premium.Value : null;
            PremiumFailure = premium.IsFailure ? premium.Error : null;

            Result<PolicyValidationReport> report = _validateDraft.Execute(Draft, PolicyStatus.Bound);
            Report = report.IsSuccess ? report.Value : null;

            if (persist)
            {
                // The store keeps documents, so a draft that does not have one yet is not written; the last
                // document that was written stays the current one (docs/policy-document.md §6.7).
                Result saved = _saveDraft.Execute(Draft);
                if (saved.IsFailure && Failure is null)
                {
                    Failure = saved.Error;
                }
            }
        }

        Changed?.Invoke();
    }
}
