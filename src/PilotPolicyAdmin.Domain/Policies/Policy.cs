using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>
/// The policy draft and its lifecycle — quote, bound, issued — with its parties, insured objects,
/// coverages and underwriting answers (ARCHITECTURE.md §1, docs/policy-document.md §3).
/// </summary>
/// <remarks>
/// <para>
/// The draft is the only mutable object of the domain. Its parts are immutable values: a party, an object,
/// a coverage and an answer are replaced, never edited in place, and the methods below are the only way in.
/// Every part is identified by its id — a second <c>Set</c> with the same id replaces the first, so a
/// duplicate cannot exist inside the draft.
/// </para>
/// <para>
/// The aggregate enforces the rules a single change can break: a bound policy does not change, a moment
/// does not run backwards, a policy number belongs to the line and the year of the bind. Whether the draft
/// is <em>acceptable</em> for the next status is not the aggregate's opinion: it is
/// <see cref="PolicyValidator"/>, which the transitions consult, and the use case asks for the full report
/// to show the reader what is missing.
/// </para>
/// <para>
/// The premium is not here. It is derived from the selections by the rating engine and never stored on the
/// draft, so a stale total cannot exist (ARCHITECTURE.md §1.4).
/// </para>
/// </remarks>
public sealed class Policy
{
    private readonly List<Party> _parties = [];
    private readonly List<InsuredObject> _objects = [];
    private readonly List<Coverage> _coverages = [];
    private readonly List<UnderwritingAnswer> _answers = [];

    private Policy(
        Guid policyId,
        string lobCode,
        int catalogVersion,
        string quoteNumber,
        DateOnly quoteDate,
        DateOnly effectiveDate,
        DateOnly expirationDate,
        string jurisdictionCode,
        string currency,
        DateTimeOffset createdAt)
    {
        PolicyId = policyId;
        LobCode = lobCode;
        CatalogVersion = catalogVersion;
        QuoteNumber = quoteNumber;
        QuoteDate = quoteDate;
        EffectiveDate = effectiveDate;
        ExpirationDate = expirationDate;
        JurisdictionCode = jurisdictionCode;
        Currency = currency;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Status = PolicyStatus.Quote;
    }

    /// <summary>The stable identity of the policy.</summary>
    public Guid PolicyId { get; }

    /// <summary>The quote number, assigned when the quote was created, for example <c>Q-AUTO-2026-000417</c>.</summary>
    public string QuoteNumber { get; }

    /// <summary>The policy number, assigned at bind; absent while the draft is a quote.</summary>
    public string? PolicyNumber { get; private set; }

    /// <summary>The lifecycle position of the policy.</summary>
    public PolicyStatus Status { get; private set; }

    /// <summary>The line of the policy; a policy is of one line only.</summary>
    public string LobCode { get; }

    /// <summary>The version of the line catalog the policy is priced with.</summary>
    public int CatalogVersion { get; }

    /// <summary>Carries the plan of a line that sells plans, for example <c>STANDARD</c> for travel.</summary>
    public string? PlanCode { get; private set; }

    /// <summary>The policy form of a homeowners policy.</summary>
    public PolicyForm? Form { get; private set; }

    /// <summary>The jurisdiction whose requirements and minimum limits apply.</summary>
    public string JurisdictionCode { get; }

    /// <summary>The currency of the policy; one per policy, and the line's.</summary>
    public string Currency { get; }

    /// <summary>The first day of cover.</summary>
    public DateOnly EffectiveDate { get; private set; }

    /// <summary>The day after the last day of cover: the term is <c>[effective, expiration)</c>.</summary>
    public DateOnly ExpirationDate { get; private set; }

    /// <summary>The day the quote was created.</summary>
    public DateOnly QuoteDate { get; }

    /// <summary>The moment the policy was bound; absent while it is a quote.</summary>
    public DateTimeOffset? BoundAt { get; private set; }

    /// <summary>The moment the policy was issued; absent before issue.</summary>
    public DateTimeOffset? IssuedAt { get; private set; }

    /// <summary>The moment the quote was created.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>The moment of the last change of the draft.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The parties of the policy.</summary>
    public IReadOnlyList<Party> Parties => _parties;

    /// <summary>The insured objects of the policy.</summary>
    public IReadOnlyList<InsuredObject> Objects => _objects;

    /// <summary>Every coverage of the policy, including the ones taken out before bind.</summary>
    public IReadOnlyList<Coverage> Coverages => _coverages;

    /// <summary>The coverages that are part of the policy.</summary>
    public IReadOnlyList<Coverage> ActiveCoverages => [.. _coverages.Where(c => c.Status == CoverageStatus.Active)];

    /// <summary>The underwriting answers of the policy.</summary>
    public IReadOnlyList<UnderwritingAnswer> Answers => _answers;

    /// <summary>
    /// Creates a quote. The shape of the identity is checked here — identifiers, codes, numbers, moments —
    /// because a draft that cannot be described cannot be stored, exported or found again. The rules of the
    /// content (dates of cover, parties, coverages) are <see cref="PolicyValidator"/>'s.
    /// </summary>
    /// <param name="policyId">The identity of the policy; not empty.</param>
    /// <param name="lobCode">The line code, for example <c>LOB_AUTO</c>.</param>
    /// <param name="catalogVersion">The version of the line catalog the policy is priced with.</param>
    /// <param name="quoteNumber">The quote number of the line and the year of <paramref name="quoteDate"/>.</param>
    /// <param name="quoteDate">The day the quote is created.</param>
    /// <param name="effectiveDate">The first day of cover.</param>
    /// <param name="expirationDate">The day after the last day of cover.</param>
    /// <param name="jurisdictionCode">The jurisdiction, as an ISO 3166-1 alpha-2 code.</param>
    /// <param name="currency">The currency of the line, as an ISO 4217 code.</param>
    /// <param name="createdAt">The moment the quote is created.</param>
    /// <returns>The quote, or the first reason it cannot be created.</returns>
    public static Result<Policy> Create(
        Guid policyId,
        string lobCode,
        int catalogVersion,
        string quoteNumber,
        DateOnly quoteDate,
        DateOnly effectiveDate,
        DateOnly expirationDate,
        string jurisdictionCode,
        string currency,
        DateTimeOffset createdAt)
    {
        if (policyId == Guid.Empty)
        {
            return Fail<Policy>(PolicyRuleCodes.IdentityInvalid, "The policy id is empty.");
        }

        if (!IsLineCode(lobCode))
        {
            return Fail<Policy>(PolicyRuleCodes.LineCodeInvalid, "A line code has the form LOB_<CODE>.");
        }

        if (catalogVersion < 1)
        {
            return Fail<Policy>(PolicyRuleCodes.CatalogVersionInvalid, "A catalog version starts at 1.");
        }

        if (!PolicyNumberFormat.IsQuoteNumber(quoteNumber, lobCode, quoteDate.Year))
        {
            return Fail<Policy>(PolicyRuleCodes.QuoteNumberInvalid, "The quote number does not match the line and the year of the quote.");
        }

        if (!IsCountryCode(jurisdictionCode))
        {
            return Fail<Policy>(PolicyRuleCodes.JurisdictionInvalid, "A jurisdiction is an ISO 3166-1 alpha-2 code.");
        }

        if (!IsCurrencyCode(currency))
        {
            return Fail<Policy>(PolicyRuleCodes.CurrencyInvalid, "A currency is an ISO 4217 code.");
        }

        if (createdAt == default)
        {
            return Fail<Policy>(PolicyRuleCodes.MomentInvalid, "The creation moment is missing.");
        }

        return Result.Success(new Policy(
            policyId,
            lobCode,
            catalogVersion,
            quoteNumber,
            quoteDate,
            effectiveDate,
            expirationDate,
            jurisdictionCode,
            currency,
            createdAt));
    }

    /// <summary>Sets the term of the policy.</summary>
    /// <param name="effectiveDate">The first day of cover.</param>
    /// <param name="expirationDate">The day after the last day of cover.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result SetTerm(DateOnly effectiveDate, DateOnly expirationDate, DateTimeOffset at)
    {
        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        EffectiveDate = effectiveDate;
        ExpirationDate = expirationDate;
        return Result.Success();
    }

    /// <summary>Sets the plan of a line that sells plans.</summary>
    /// <param name="planCode">The plan code, or null where the line has no plans.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result SetPlan(string? planCode, DateTimeOffset at)
    {
        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        PlanCode = planCode;
        return Result.Success();
    }

    /// <summary>Sets the policy form of a homeowners policy.</summary>
    /// <param name="form">The form, or null for a line that has none.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result SetForm(PolicyForm? form, DateTimeOffset at)
    {
        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        Form = form;
        return Result.Success();
    }

    /// <summary>Adds a party, or replaces the party with the same id.</summary>
    /// <param name="party">The party.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result SetParty(Party party, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (party.PartyId == Guid.Empty)
        {
            return Fail(PolicyRuleCodes.IdentityInvalid, "A party id cannot be empty.");
        }

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        Upsert(_parties, party, candidate => candidate.PartyId == party.PartyId);
        return Result.Success();
    }

    /// <summary>Removes a party from the draft.</summary>
    /// <param name="partyId">The party.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change or has no such party.</returns>
    public Result RemoveParty(Guid partyId, DateTimeOffset at)
    {
        if (FindParty(partyId) is null)
        {
            return Fail(PolicyRuleCodes.NotFound, "There is no such party in the draft.");
        }

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        _parties.RemoveAll(party => party.PartyId == partyId);
        return Result.Success();
    }

    /// <summary>Adds an insured object, or replaces the object with the same id.</summary>
    /// <param name="insuredObject">The object.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result SetObject(InsuredObject insuredObject, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(insuredObject);
        if (insuredObject.ObjectId == Guid.Empty)
        {
            return Fail(PolicyRuleCodes.IdentityInvalid, "An insured object id cannot be empty.");
        }

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        Upsert(_objects, insuredObject, candidate => candidate.ObjectId == insuredObject.ObjectId);
        return Result.Success();
    }

    /// <summary>Removes an insured object from the draft.</summary>
    /// <param name="objectId">The object.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change or has no such object.</returns>
    public Result RemoveObject(Guid objectId, DateTimeOffset at)
    {
        if (FindObject(objectId) is null)
        {
            return Fail(PolicyRuleCodes.NotFound, "There is no such insured object in the draft.");
        }

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        _objects.RemoveAll(insuredObject => insuredObject.ObjectId == objectId);
        return Result.Success();
    }

    /// <summary>Adds a coverage, or replaces the coverage with the same id.</summary>
    /// <param name="coverage">The coverage with its limits and deductibles.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result SetCoverage(Coverage coverage, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(coverage);
        if (coverage.CoverageId == Guid.Empty)
        {
            return Fail(PolicyRuleCodes.IdentityInvalid, "A coverage id cannot be empty.");
        }

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        Upsert(_coverages, coverage, candidate => candidate.CoverageId == coverage.CoverageId);
        return Result.Success();
    }

    /// <summary>
    /// Takes a coverage out of the policy. The record stays with the status
    /// <see cref="CoverageStatus.Removed"/>, so the change stays visible in the document; deleting it would
    /// erase the fact that it was once chosen.
    /// </summary>
    /// <param name="coverageId">The coverage.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change or has no such coverage.</returns>
    public Result RemoveCoverage(Guid coverageId, DateTimeOffset at)
    {
        int index = _coverages.FindIndex(coverage => coverage.CoverageId == coverageId);
        if (index < 0)
        {
            return Fail(PolicyRuleCodes.NotFound, "There is no such coverage in the draft.");
        }

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        _coverages[index] = _coverages[index] with { Status = CoverageStatus.Removed };
        return Result.Success();
    }

    /// <summary>
    /// Records an answer, or replaces the answer to the same question about the same subject. The identity
    /// of an answer is its question code together with the object and the party it is about.
    /// </summary>
    /// <param name="answer">The answer.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result SetAnswer(UnderwritingAnswer answer, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(answer);

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        Upsert(_answers, answer, candidate => IsSameQuestion(candidate, answer));
        return Result.Success();
    }

    /// <summary>Removes the answer to a question about a subject, for example when the question stops being shown.</summary>
    /// <param name="questionCode">The question code.</param>
    /// <param name="objectId">The object the answer is about, if any.</param>
    /// <param name="partyId">The party the answer is about, if any.</param>
    /// <param name="at">The moment of the change.</param>
    /// <returns>Success, or the reason the draft cannot change.</returns>
    public Result RemoveAnswer(string questionCode, Guid? objectId, Guid? partyId, DateTimeOffset at)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(questionCode);

        if (BeginEdit(at) is { IsFailure: true } blocked)
        {
            return blocked;
        }

        _answers.RemoveAll(answer => IsSameQuestion(answer, questionCode, objectId, partyId));
        return Result.Success();
    }

    /// <summary>
    /// Resolves the amounts of the limits that are not entered by the reader: the insured value of an
    /// object, and a percentage of another coverage's limit.
    /// </summary>
    /// <remarks>
    /// A limit of scope <see cref="LimitScope.SumInsured"/> carries the value of its object, and a derived
    /// limit carries the percentage of its base limit that the catalog publishes. A base coverage that is
    /// no longer selected leaves its derived limit as it is and is reported by the validator, because a
    /// silent zero would look like a deliberate amount.
    /// </remarks>
    public void ResolveLimits()
    {
        for (int index = 0; index < _coverages.Count; index++)
        {
            Coverage coverage = _coverages[index];
            if (coverage.Status != CoverageStatus.Active || coverage.Limits.Count == 0)
            {
                continue;
            }

            decimal? sumInsured = FindObject(coverage.ObjectId)?.SumInsured;
            _coverages[index] = coverage with
            {
                Limits = [.. coverage.Limits.Select(limit =>
                    limit.Scope == LimitScope.SumInsured && limit.DerivedFrom is null && sumInsured is not null
                        ? limit with { Amount = sumInsured.Value }
                        : limit)],
            };
        }

        for (int index = 0; index < _coverages.Count; index++)
        {
            Coverage coverage = _coverages[index];
            if (coverage.Status != CoverageStatus.Active || !coverage.Limits.Any(limit => limit.DerivedFrom is not null))
            {
                continue;
            }

            _coverages[index] = coverage with { Limits = [.. coverage.Limits.Select(ResolveDerived)] };
        }
    }

    /// <summary>Finds a party of the policy, or <see langword="null"/>.</summary>
    /// <param name="partyId">The party.</param>
    public Party? FindParty(Guid partyId) => _parties.FirstOrDefault(party => party.PartyId == partyId);

    /// <summary>Finds an insured object of the policy, or <see langword="null"/>.</summary>
    /// <param name="objectId">The object.</param>
    public InsuredObject? FindObject(Guid? objectId) =>
        objectId is null ? null : _objects.FirstOrDefault(insuredObject => insuredObject.ObjectId == objectId);

    /// <summary>Finds a coverage of the policy, or <see langword="null"/>.</summary>
    /// <param name="coverageId">The coverage.</param>
    public Coverage? FindCoverage(Guid coverageId) =>
        _coverages.FirstOrDefault(coverage => coverage.CoverageId == coverageId);

    /// <summary>
    /// Binds the policy: assigns the policy number, freezes the premium and closes the draft. The transition
    /// happens only for a quote that satisfies every rule of bind, and only with the number of this line
    /// and the year of the bind.
    /// </summary>
    /// <param name="line">The catalog version the policy is validated against.</param>
    /// <param name="policyNumber">The policy number assigned by the application.</param>
    /// <param name="boundAt">The moment of the bind.</param>
    /// <returns>Success, or the first reason the policy cannot be bound.</returns>
    public Result Bind(LineDefinition line, string policyNumber, DateTimeOffset boundAt)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (Status != PolicyStatus.Quote)
        {
            return Fail(PolicyRuleCodes.StatusInvalid, "Only a quote is bound.");
        }

        if (!PolicyNumberFormat.IsPolicyNumber(policyNumber, LobCode, boundAt.Year))
        {
            return Fail(PolicyRuleCodes.PolicyNumberInvalid, "The policy number does not match the line and the year of the bind.");
        }

        if (boundAt < UpdatedAt)
        {
            return Fail(PolicyRuleCodes.MomentInvalid, "The policy cannot be bound earlier than its last change.");
        }

        PolicyValidationReport report = PolicyValidator.Validate(this, line, PolicyStatus.Bound);
        if (!report.IsValid)
        {
            return Result.Failure(FirstStop(report));
        }

        PolicyNumber = policyNumber;
        BoundAt = boundAt;
        Status = PolicyStatus.Bound;
        UpdatedAt = boundAt;
        return Result.Success();
    }

    /// <summary>
    /// Issues the policy: records the moment, after which the policy document is final. The premium of the
    /// moment is reproduced from the snapshot by the caller before it issues (docs/policy-document.md §3).
    /// </summary>
    /// <param name="issuedAt">The moment of the issue.</param>
    /// <returns>Success, or the reason the policy cannot be issued.</returns>
    public Result Issue(DateTimeOffset issuedAt)
    {
        if (Status != PolicyStatus.Bound)
        {
            return Fail(PolicyRuleCodes.StatusInvalid, "Only a bound policy is issued.");
        }

        if (BoundAt is not { } boundAt || issuedAt < boundAt)
        {
            return Fail(PolicyRuleCodes.MomentInvalid, "The policy cannot be issued before it was bound.");
        }

        IssuedAt = issuedAt;
        Status = PolicyStatus.Issued;
        UpdatedAt = issuedAt;
        return Result.Success();
    }

    /// <summary>
    /// Checks that the draft may change now and records the moment of the change. A bound policy is final in
    /// the pilot — an endorsement is another document — and a change cannot be older than the previous one,
    /// because the document keeps the moments in order.
    /// </summary>
    private Result BeginEdit(DateTimeOffset at)
    {
        if (Status != PolicyStatus.Quote)
        {
            return Fail(PolicyRuleCodes.NotEditable, "Only a quote is edited.");
        }

        if (at < UpdatedAt)
        {
            return Fail(PolicyRuleCodes.MomentInvalid, "A change cannot be older than the previous one.");
        }

        UpdatedAt = at;
        return Result.Success();
    }

    /// <summary>The limit with its derived amount, or the limit unchanged when its base is not selected.</summary>
    private Limit ResolveDerived(Limit limit)
    {
        if (limit.DerivedFrom is not { } derivation)
        {
            return limit;
        }

        decimal? baseAmount = _coverages
            .FirstOrDefault(coverage => coverage.Status == CoverageStatus.Active
                && string.Equals(coverage.Code, derivation.CoverageCode, StringComparison.Ordinal))
            ?.Limits.FirstOrDefault(candidate => candidate.Scope == limit.Scope)
            ?.Amount;

        return baseAmount is { } amount
            ? limit with { Amount = Round(amount * derivation.Percent / 100m) }
            : limit;
    }

    /// <summary>The first finding that stops the policy, as the failure of the transition.</summary>
    private static Error FirstStop(PolicyValidationReport report)
    {
        PolicyIssue issue = report.Issues.First(finding => finding.Level != ValidationLevel.Warn);
        return issue.Subject is null
            ? new Error(issue.Code, "The draft does not satisfy the rules of its status.")
            : new Error(issue.Code, $"The draft does not satisfy the rules of its status: {issue.Subject}.");
    }

    /// <summary>Adds the item, or replaces the one the predicate matches: an id is the identity.</summary>
    private static void Upsert<T>(List<T> items, T item, Predicate<T> matches)
    {
        int index = items.FindIndex(matches);
        if (index < 0)
        {
            items.Add(item);
        }
        else
        {
            items[index] = item;
        }
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static bool IsSameQuestion(UnderwritingAnswer candidate, UnderwritingAnswer answer) =>
        IsSameQuestion(candidate, answer.QuestionCode, answer.ObjectId, answer.PartyId);

    private static bool IsSameQuestion(
        UnderwritingAnswer candidate,
        string questionCode,
        Guid? objectId,
        Guid? partyId) =>
        string.Equals(candidate.QuestionCode, questionCode, StringComparison.Ordinal)
        && candidate.ObjectId == objectId
        && candidate.PartyId == partyId;

    private static bool IsLineCode(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.StartsWith("LOB_", StringComparison.Ordinal)
        && value.Length > 4
        && value.All(character => char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character == '_');

    private static bool IsCountryCode(string? value) =>
        value is { Length: 2 } && value.All(char.IsAsciiLetterUpper);

    private static bool IsCurrencyCode(string? value) =>
        value is { Length: 3 } && value.All(char.IsAsciiLetterUpper);

    private static Result Fail(string code, string message) => Result.Failure(Error.Of(code, message));

    private static Result<T> Fail<T>(string code, string message) => Result.Failure<T>(Error.Of(code, message));
}
