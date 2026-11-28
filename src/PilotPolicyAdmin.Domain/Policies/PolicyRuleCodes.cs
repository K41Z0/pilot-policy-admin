namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>
/// The stable codes of the policy rules, in the shape <c>area.code</c> a caller branches on and the user
/// interface translates (ARCHITECTURE.md §4.14). The rules themselves are in
/// <see cref="PolicyValidator"/>; docs/policy-rules.md explains each one and the status it applies from.
/// </summary>
/// <remarks>
/// The codes are public because they are part of the contract: a resource key of the user interface is
/// this code, and the document records the reason of a referral by it.
/// </remarks>
public static class PolicyRuleCodes
{
    // The policy against its line.
    /// <summary>The policy is of another line than the catalog entry it is checked against.</summary>
    public const string LineMismatch = "policy.line_mismatch";

    /// <summary>The policy records another catalog version than the one it is checked against.</summary>
    public const string CatalogMismatch = "policy.catalog_mismatch";

    /// <summary>The policy is in another currency than the line.</summary>
    public const string CurrencyMismatch = "policy.currency_mismatch";

    /// <summary>The term of the policy is not the one the line sells.</summary>
    public const string TermInvalid = "policy.term_invalid";

    /// <summary>The quote is dated after the cover starts.</summary>
    public const string QuoteDateInvalid = "policy.quote_date_invalid";

    /// <summary>The cover does not contain the trip it insures.</summary>
    public const string TravelCoverageInvalid = "policy.travel_coverage_invalid";

    /// <summary>A moment of the policy is out of order.</summary>
    public const string MomentInvalid = "policy.moment_invalid";

    /// <summary>The policy is in a status the operation does not accept.</summary>
    public const string StatusInvalid = "policy.status_invalid";

    /// <summary>The policy is no longer a quote and cannot be changed.</summary>
    public const string NotEditable = "policy.not_editable";

    /// <summary>The identity of the policy is not usable.</summary>
    public const string IdentityInvalid = "policy.identity_invalid";

    /// <summary>The line code does not have the form of a line code.</summary>
    public const string LineCodeInvalid = "policy.line_code_invalid";

    /// <summary>The catalog version is not a version.</summary>
    public const string CatalogVersionInvalid = "policy.catalog_version_invalid";

    /// <summary>The quote number does not have the shape of a quote number of this line.</summary>
    public const string QuoteNumberInvalid = "policy.quote_number_invalid";

    /// <summary>The policy number does not have the shape of a policy number of this line and year.</summary>
    public const string PolicyNumberInvalid = "policy.policy_number_invalid";

    /// <summary>The jurisdiction code is not an ISO 3166-1 alpha-2 code.</summary>
    public const string JurisdictionInvalid = "policy.jurisdiction_invalid";

    /// <summary>The currency is not an ISO 4217 code.</summary>
    public const string CurrencyInvalid = "policy.currency_invalid";

    /// <summary>The policy form is missing where the line needs one, or set where it does not.</summary>
    public const string FormInvalid = "policy.form_invalid";

    /// <summary>The entity is not part of the policy.</summary>
    public const string NotFound = "policy.not_found";

    // Parties.
    /// <summary>The policy has no party.</summary>
    public const string PartyMissing = "party.missing";

    /// <summary>The policy does not have exactly one named insured.</summary>
    public const string NamedInsuredCount = "party.named_insured_count";

    /// <summary>A party holds no role.</summary>
    public const string PartyRoleMissing = "party.role_missing";

    /// <summary>A party carries the fields of the other party type.</summary>
    public const string PartyTypeFields = "party.type_fields";

    /// <summary>A party lacks the name, the identifier or the address a bound policy needs.</summary>
    public const string PartyIdentityMissing = "party.identity_missing";

    /// <summary>A driver lacks a date of birth or a licence since-date.</summary>
    public const string DriverIncomplete = "party.driver_incomplete";

    /// <summary>A financed object has no mortgagee or loss payee on the policy.</summary>
    public const string LossPayeeMissing = "party.loss_payee_missing";

    // Insured objects.
    /// <summary>The policy has no insured object.</summary>
    public const string ObjectMissing = "object.missing";

    /// <summary>An object is not of the kind the line insures.</summary>
    public const string ObjectTypeMismatch = "object.type_mismatch";

    /// <summary>An object lacks a detail the document requires, or a detail is out of range.</summary>
    public const string ObjectDetailsMissing = "object.details_missing";

    /// <summary>The vehicle identification number is not a VIN.</summary>
    public const string VinInvalid = "object.vin_invalid";

    /// <summary>The replacement cost of a dwelling is not a positive amount.</summary>
    public const string ReplacementCostInvalid = "object.replacement_cost_invalid";

    /// <summary>The dates of a trip are missing or do not run forward.</summary>
    public const string TripDatesInvalid = "object.trip_dates_invalid";

    /// <summary>The cost of a trip is missing or negative.</summary>
    public const string TripCostInvalid = "object.trip_cost_invalid";

    /// <summary>A traveller of a trip is not a party of the policy.</summary>
    public const string TravellerUnknown = "object.traveller_unknown";

    /// <summary>A limit is the insured value of an object that carries none.</summary>
    public const string SumInsuredMissing = "object.sum_insured_missing";

    /// <summary>Two objects of the policy carry the same vehicle identification number.</summary>
    public const string DuplicateVin = "object.duplicate_vin";

    // Coverages.
    /// <summary>The policy has no active coverage.</summary>
    public const string CoverageMissing = "coverage.missing";

    /// <summary>The catalog version of the policy does not offer the coverage.</summary>
    public const string CoverageUnknown = "coverage.unknown";

    /// <summary>Two active coverages of one object carry the same code.</summary>
    public const string CoverageDuplicate = "coverage.duplicate";

    /// <summary>A coverage of object scope has no object.</summary>
    public const string CoverageObjectRequired = "coverage.object_required";

    /// <summary>A coverage names an object that is not part of the policy.</summary>
    public const string CoverageObjectUnknown = "coverage.object_unknown";

    /// <summary>A coverage of policy scope names an object.</summary>
    public const string CoverageObjectForbidden = "coverage.object_forbidden";

    /// <summary>A coverage repeats a category or a scope the catalog does not give it.</summary>
    public const string CoverageAttributeMismatch = "coverage.attribute_mismatch";

    /// <summary>A coverage has no limit.</summary>
    public const string CoverageLimitMissing = "coverage.limit_missing";

    /// <summary>The chosen limits are not one of the limit sets the coverage offers.</summary>
    public const string CoverageLimitUnknown = "coverage.limit_unknown";

    /// <summary>A coverage the line always requires is not selected.</summary>
    public const string MandatoryCoverageMissing = "coverage.mandatory_missing";

    /// <summary>A choice between combinations of coverages is not satisfied.</summary>
    public const string CoverageRequirementUnmet = "coverage.requirement_unmet";

    /// <summary>A financed object lacks a coverage the line requires with it.</summary>
    public const string FinancingCoverageMissing = "coverage.financing_missing";

    // Limits and deductibles.
    /// <summary>A limit has no positive amount and is not derived.</summary>
    public const string LimitAmountInvalid = "limit.amount_invalid";

    /// <summary>A derived limit names a base coverage that is not selected or has no such limit.</summary>
    public const string DerivedBaseMissing = "limit.derived_base_missing";

    /// <summary>A derived limit does not carry the resolved percentage of its base limit.</summary>
    public const string DerivedAmountMismatch = "limit.derived_amount_mismatch";

    /// <summary>A limit of insured value does not equal the value of its object.</summary>
    public const string SumInsuredMismatch = "limit.sum_insured_mismatch";

    /// <summary>A deductible does not match its type: a percentage above 100, day fractions, a negative amount.</summary>
    public const string DeductibleInvalid = "deductible.invalid";

    /// <summary>The chosen deductible is not one the coverage offers.</summary>
    public const string DeductibleUnknown = "deductible.unknown";

    /// <summary>A deductible is above the limit it applies to.</summary>
    public const string DeductibleAboveLimit = "deductible.above_limit";

    /// <summary>A coverage offering a grouped deductible carries none of the group.</summary>
    public const string DeductibleGroupMissing = "deductible.group_missing";

    /// <summary>The coverages of one deductible group carry different deductibles.</summary>
    public const string DeductibleGroupConflict = "deductible.group_conflict";

    // Underwriting.
    /// <summary>The answer names a question the catalog version does not ask.</summary>
    public const string QuestionUnknown = "answer.question_unknown";

    /// <summary>The answer was given to another version of the question.</summary>
    public const string AnswerStaleVersion = "answer.stale_version";

    /// <summary>The answer is of another type than the question expects.</summary>
    public const string AnswerTypeMismatch = "answer.type_mismatch";

    /// <summary>The answer is not one of the options of the question.</summary>
    public const string AnswerOptionUnknown = "answer.option_unknown";

    /// <summary>The answer is not a usable value of its type.</summary>
    public const string AnswerValueInvalid = "answer.value_invalid";

    /// <summary>The answer names a party that is not part of the policy.</summary>
    public const string AnswerPartyUnknown = "answer.party_unknown";

    /// <summary>The answer names an object that is not part of the policy.</summary>
    public const string AnswerObjectUnknown = "answer.object_unknown";

    /// <summary>A question required at this status is unanswered.</summary>
    public const string AnswerMissing = "answer.missing";

    /// <summary>An answer requires a coverage that is not selected.</summary>
    public const string RequiredCoverageMissing = "answer.coverage_missing";

    /// <summary>An answer sends the policy to manual review; it cannot be bound automatically.</summary>
    public const string Referred = "underwriting.referred";

    /// <summary>An answer declines the risk; the policy cannot be bound.</summary>
    public const string Declined = "underwriting.declined";
}
