using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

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
/// The draft lives in memory for the length of the run. Persisting it — the draft store the architecture
/// names, keyed by the document — is the slice that owns the JSON document and its storage, and it replaces
/// this field with an identity and a store call.
/// </para>
/// </remarks>
public sealed class WizardSession
{
    private readonly ILineCatalog _catalog;
    private readonly IClock _clock;
    private readonly StartPolicyDraft _start;
    private readonly SaveParty _saveParty;
    private readonly SaveInsuredObject _saveObject;
    private readonly SetPolicyForm _setForm;
    private readonly SelectCoverage _selectCoverage;
    private readonly AnswerQuestion _answerQuestion;
    private readonly RateDraft _rateDraft;
    private readonly ValidateDraft _validateDraft;
    private readonly BindPolicy _bindPolicy;
    private readonly IssuePolicy _issuePolicy;

    /// <summary>Creates the session over the use cases of the draft lifecycle.</summary>
    public WizardSession(
        ILineCatalog catalog,
        IClock clock,
        StartPolicyDraft start,
        SaveParty saveParty,
        SaveInsuredObject saveObject,
        SetPolicyForm setForm,
        SelectCoverage selectCoverage,
        AnswerQuestion answerQuestion,
        RateDraft rateDraft,
        ValidateDraft validateDraft,
        BindPolicy bindPolicy,
        IssuePolicy issuePolicy)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(saveParty);
        ArgumentNullException.ThrowIfNull(saveObject);
        ArgumentNullException.ThrowIfNull(setForm);
        ArgumentNullException.ThrowIfNull(selectCoverage);
        ArgumentNullException.ThrowIfNull(answerQuestion);
        ArgumentNullException.ThrowIfNull(rateDraft);
        ArgumentNullException.ThrowIfNull(validateDraft);
        ArgumentNullException.ThrowIfNull(bindPolicy);
        ArgumentNullException.ThrowIfNull(issuePolicy);

        _catalog = catalog;
        _clock = clock;
        _start = start;
        _saveParty = saveParty;
        _saveObject = saveObject;
        _setForm = setForm;
        _selectCoverage = selectCoverage;
        _answerQuestion = answerQuestion;
        _rateDraft = rateDraft;
        _validateDraft = validateDraft;
        _bindPolicy = bindPolicy;
        _issuePolicy = issuePolicy;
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

    /// <summary>Saves the party of the draft.</summary>
    /// <param name="party">The party and the roles it holds.</param>
    public Result SaveParty(Party party) => Apply(() => _saveParty.Execute(Draft!, party));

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

    /// <summary>Issues the bound policy.</summary>
    public Result Issue() => Apply(() => _issuePolicy.Execute(Draft!));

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

    /// <summary>Recomputes the premium and the findings, and tells the components.</summary>
    private void Refresh()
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
        }

        Changed?.Invoke();
    }
}
