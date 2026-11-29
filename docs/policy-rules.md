# The policy rules

What a policy draft must satisfy, at which status, and what happens when it does not. The rules are held by
`PilotPolicyAdmin.Domain` and proved by `tests/PilotPolicyAdmin.Domain.Tests`, one test per rule.

`docs/policy-document.md` says which fields a document carries at which status and which invariants a schema
cannot express; this page is the list of the checks behind them. If the two disagree, the code and its tests
are right and this page is the bug.

---

## §1 Statuses

`QUOTE → BOUND → ISSUED`, forward only. A draft is a quote; a bound policy is frozen; an issued policy is
final. The status is an ordered value: a rule declared for a status is checked from that status onward, so a
rule of bind does not fire on a quote that is still being filled in.

| Status | What the draft must satisfy |
|---|---|
| `QUOTE` | a line, a catalog version and a currency; a term and a quote date; exactly one named insured and at least one insured object of the line; at least one coverage with a limit, and the coverages the line requires; limits and deductibles the catalog offers; the answers the line requires at quote, of the right type; no answer that declines the risk |
| `BOUND` | everything of a quote, plus the completeness of the parties and the answers the line requires at bind, and no open referral |
| `ISSUED` | everything of bind, plus the issue moment in order |

A referral (`REFER`) does not block a field: it keeps the policy a quote and sends it to manual review
(`docs/policy-document.md` §3). A warning (`WARN`) is a finding a person reads; it does not stop the policy. A
`DECLINE` answer refuses the risk.

---

## §2 Levels

| Level | Meaning |
|---|---|
| `Block` | the policy cannot move to the next status until the finding is resolved |
| `Refer` | the policy stays a quote and needs a person; it is not bound automatically |
| `Warn` | the finding is reported and a person decides; the policy may move on |

A report is valid when it has no `Block` and no `Refer` finding. The referral of a draft is **derived** from
its answers and the catalog, not stored: the document's `policy.referralReasons` is the list of the open
referrals at the moment of the export.

---

## §3 The rules

Checked by `PolicyValidator.Validate(policy, line, stage)`. Codes are stable and are the resource keys of the
user interface (`ARCHITECTURE.md` §4.14); the subject of a finding names the coverage, the field or the party
it is about.

### The policy and its line

| Code | Level | From | Rule |
|---|---|---|---|
| `policy.line_mismatch` | Block | Quote | the draft is of the line it is validated against; one policy, one line |
| `policy.catalog_mismatch` | Block | Quote | the catalog version of the draft is the version of the line; a policy is never re-rated with another version |
| `policy.currency_mismatch` | Block | Quote | one currency per policy, and it is the line's |
| `policy.form_invalid` | Block | Quote | a homeowners policy carries HO-2, HO-3 or HO-5; an auto or travel policy carries none |
| `policy.term_invalid` | Block | Quote | the cover runs forward; a line that sells a year of cover sells a year of cover |
| `policy.quote_date_invalid` | Block | Quote | the quote is not dated after the cover starts |
| `policy.travel_coverage_invalid` | Block | Quote | the cover contains the trip it insures |
| `policy.moment_invalid` | Block | Bound | the moments run forward: bound at or after the last change, issued at or after the bind |

### Parties

| Code | Level | From | Rule |
|---|---|---|---|
| `party.missing` | Block | Quote | the policy has at least one party |
| `party.named_insured_count` | Block | Quote | exactly one party holds `NAMED_INSURED` |
| `party.role_missing` | Block | Quote | a party exists only in the roles it holds |
| `party.type_fields` | Block | Quote | a natural person carries no legal name and no VAT number; an organization carries no date of birth |
| `party.identity_missing` | Block | Bound | a bound policy names every party, identifies it, and has its address |
| `party.driver_incomplete` | Block | Bound | a driver carries a date of birth and a licence since-date |
| `party.loss_payee_missing` | Block | Quote | a leased or financed object has a mortgagee or loss payee on the policy |

**Who owns a traveller's identity.** A traveller of a trip is a party of the policy, and the party record
owns its identity: the step that adds a traveller collects the name, the personal code, the date of birth
and the address that `party.identity_missing` asks of every party, and it writes the same party when the
reader corrects one. A traveller taken off the trip is removed from the draft with it: a party no step shows
is a party the rules still check and the reader cannot correct, so the two changes are one.

### Insured objects

| Code | Level | From | Rule |
|---|---|---|---|
| `object.missing` | Block | Quote | at least one insured object |
| `object.type_mismatch` | Block | Quote | every object is of the kind the line insures |
| `object.details_missing` | Block | Quote | an object carries the details its kind needs, and a value in range (a protection class is 1 to 10) |
| `object.vin_invalid` | Block | Quote | a VIN is seventeen characters without I, O and Q |
| `object.replacement_cost_invalid` | Block | Quote | the replacement cost of a dwelling is a positive amount |
| `object.trip_dates_invalid` | Block | Quote | the dates of a trip exist and run forward |
| `object.trip_cost_invalid` | Block | Quote | the cost of a trip is zero or more |
| `object.traveller_unknown` | Block | Quote | every traveller is a party of this policy |
| `object.sum_insured_missing` | Block | Quote | a limit of insured value has an object that carries one |
| `object.duplicate_vin` | **Warn** | Quote | two vehicles of the draft carry one VIN: a data error a person confirms |

### Coverages

| Code | Level | From | Rule |
|---|---|---|---|
| `coverage.missing` | Block | Quote | at least one active coverage |
| `coverage.unknown` | Block | Quote | the coverage code exists in the catalog version named by the policy |
| `coverage.attribute_mismatch` | Block | Quote | the category and the scope of the coverage are the ones the catalog gives it |
| `coverage.duplicate` | Block | Quote | one object carries a code once |
| `coverage.object_required` | Block | Quote | a coverage of object scope names its object |
| `coverage.object_unknown` | Block | Quote | the object it names is part of the draft |
| `coverage.object_forbidden` | Block | Quote | a coverage of policy scope names no object |
| `coverage.limit_missing` | Block | Quote | an active coverage carries at least one limit |
| `coverage.mandatory_missing` | Block | Quote | a coverage the line always requires is selected |
| `coverage.requirement_unmet` | Block | Quote | exactly one alternative of a coverage requirement is fully selected — the auto liability either as bodily injury and property damage or as a combined single limit |
| `coverage.financing_missing` | Block | Quote | a leased or financed vehicle carries the coverages the line requires with it |

### Limits and deductibles

| Code | Level | From | Rule |
|---|---|---|---|
| `coverage.limit_unknown` | Block | Quote | the chosen limits are one of the limit sets the coverage publishes, in its order |
| `limit.amount_invalid` | Block | Quote | an entered amount is positive |
| `limit.sum_insured_mismatch` | Block | Quote | a limit of insured value carries the value of its object |
| `limit.derived_base_missing` | Block | Quote | the base coverage of a derived limit is selected and carries that limit |
| `limit.derived_amount_mismatch` | Block | Quote | a derived limit carries the published percentage of its base limit, to cents |
| `deductible.invalid` | Block | Quote | the type and the value agree: a percentage is 0 to 100, a waiting period is whole days |
| `deductible.unknown` | Block | Quote | the chosen deductible is one the coverage offers |
| `deductible.above_limit` | Block | Quote | a deductible is not above the limit it applies to |
| `deductible.group_missing` | Block | Quote | a coverage that offers a deductible group carries it |
| `deductible.group_conflict` | Block | Quote | one deductible group is chosen once: the base deductible of A is the one of B, C and D |

### Underwriting

| Code | Level | From | Rule |
|---|---|---|---|
| `answer.question_unknown` | Block | Quote | the answer names a question the catalog version asks |
| `answer.stale_version` | Block | Quote | the answer is given to the current version of the question; an answer to an older version is not reused |
| `answer.type_mismatch` | Block | Quote | the value is of the type the question publishes |
| `answer.option_unknown` | Block | Quote | an option answer is one of the options of the question |
| `answer.value_invalid` | Block | Quote | the value is usable: a whole number where the question asks one, a positive amount of money, a period that runs forward, a two-letter country |
| `answer.object_unknown` | Block | Quote | the object an answer is about is part of the draft |
| `answer.party_unknown` | Block | Quote | the party an answer is about is part of the draft |
| `answer.missing` | Block | Quote / Bound | a question the line requires at this status is answered — and a question that is not shown is not required |
| `answer.coverage_missing` | Block | Quote | the coverage an answer requires is selected on the subject it names |
| the reason of the effect | **Refer** | Quote | an answer with a `REFER` effect keeps the policy a quote; the finding is the reason code the catalog gives, for example `underwriting.commercial_use` |
| the reason of the effect | Block | Quote | an answer with a `DECLINE` effect refuses the risk, with the reason code the catalog gives |

An effect fires on the answer it names — a value such as `LEASED`, a yes, or a threshold. A threshold is read
in the unit of the answer: the value of a number, the days of a period, the years of the oldest party a list
names. That is how "a trip longer than 90 days is referred" and "a traveller of 76 or more is referred" are
catalog data rather than code.

---

## §4 What the aggregate refuses itself

`Policy` enforces what a single change can break, before any rule runs:

| Code | When |
|---|---|
| `policy.status_invalid` | a transition from a status that does not allow it: bind a policy that is not a quote, issue one that is not bound |
| `policy.not_editable` | a change to a bound policy — an endorsement is another document, outside the pilot |
| `policy.moment_invalid` | a change or a bind earlier than the previous moment, or the issue before the bind |
| `policy.not_found` | an edit or a removal of an entity the draft does not hold |
| `policy.identity_invalid` | an empty policy id, party id, insured object id or coverage id: an entity without an identity is not an entity |
| `policy.line_code_invalid` | a line code that is not of the form `LOB_<CODE>` |
| `policy.catalog_version_invalid` | a catalog version below 1 |
| `policy.quote_number_invalid` | a quote number that is not `Q-<LINE>-<YEAR>-<SEQUENCE>` of this line and the year of the quote |
| `policy.policy_number_invalid` | a policy number that is not `<LINE>-<YEAR>-<SEQUENCE>` of this line and the year of the bind |
| `policy.jurisdiction_invalid` | a jurisdiction that is not an ISO 3166-1 alpha-2 code |
| `policy.currency_invalid` | a currency that is not an ISO 4217 code |

`Policy.Bind` validates the draft against the catalog for the bind status and refuses with the first finding
that is not a warning, so a policy cannot be bound around the rules even if a caller forgets to ask for the
report first.

The amount of a limit is resolved, never entered: `Policy.ResolveLimits` writes the insured value of the
object into a limit of that scope and the published percentage of the base limit into a derived one. A base
coverage that is no longer selected leaves its derived limit as it was and is reported by
`limit.derived_base_missing`, because a silent zero would look like a deliberate amount.

---

## §5 What is not here, and where it is

| Rule | Where it lives |
|---|---|
| the premium: one row per coverage, the line minimum, the fees, the tax, and the row-by-row reproduction of the snapshot | the rating engine, `docs/rating-model-v1.md` §1–§3 — the draft stores no premium, so a stale total cannot exist |
| the exposure of a coverage whose basis names an amount the object does not carry, for example the cost of a vehicle when new | the rating engine's `rating.exposure_unknown`; the object's insured value is part of the draft, the rate basis is part of the pricing |
| a VIN already insured on **another** active policy | the application, which is the only place that knows the other policies; the draft itself warns about a repeat inside one policy |
| the structure of the document, the order of the moments it carries and the strictness of the import | `docs/policy-document.md` §4–§6, and the document builder of the application layer |
| endorsements, renewals, cancellation | out of the pilot: each would be a document of its own |
