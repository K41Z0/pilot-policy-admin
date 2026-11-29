# The policy document

The JSON behind **View policy JSON**, the file the user downloads and loads back, and the unit a
backend would exchange. The structural contract is `docs/policy-schema-v1.json` (JSON Schema
2020-12); this page carries what a schema cannot: which fields exist at which status, the
invariants between blocks, and the rules of versioning, export and import.

The schema is the source of truth for structure. If this page and the schema disagree, the
schema is right and this page is the bug.

---

## §1 One document, one policy, one line

A document describes one policy of one line of business. Bundles (auto and property in one
policy), endorsements and renewals are out of scope; each would be a document of its own with
its own identifiers. `policy.lobCode` and `policy.catalogVersion` record the line **and the
catalog version**, because a policy is only reproducible against the catalog that priced it.

The document is generated: the UI writes it from the draft, and an imported file is treated as
untrusted input (§6). No field is entered by hand — in particular no premium figure is.

---

## §2 Blocks

| Block | Holds | Required |
|---|---|---|
| `schemaVersion` | `"1.0"` — version of this format | always |
| `policy` | identity, lifecycle status, line and catalog version, plan, jurisdiction, currency, term dates, bind and issue moments, open referrals | always |
| `parties` | every party in the roles it holds: named insured, driver, additional insured, mortgagee, beneficiary, agent | at least one |
| `objects` | the subject of insurance: vehicle, property location or trip, with its line-specific details | at least one |
| `coverages` | the selected coverages, each with its limits, its deductibles and the object it applies to | at least one |
| `underwriting` | the answers to the questions of the catalog version | always (an empty list when the line asks none) |
| `premium` | the rating snapshot: rows, adjustments, net, fees, tax, total | always |
| `audit` | creation and last-change moments (UTC) | always |

Only **selected** coverages appear. A declined coverage is the absence of a coverage code, not
a `REMOVED` entry: the catalog already knows the full offer, so a second record of "not
chosen" would be a second truth. `status: REMOVED` exists only for a coverage that was selected
and then taken out before bind, so the change stays visible.

Amounts are numbers in `policy.currency`, never formatted strings: the document is data, and
formatting belongs to the UI. One currency per policy; no conversion anywhere.

---

## §3 Status and the fields it requires

`QUOTE → BOUND → ISSUED`, forward only. No cancellation, reinstatement or renewal in the pilot.

| Field | QUOTE | BOUND | ISSUED |
|---|---|---|---|
| `policy.policyId` | required | required | required |
| `policy.quoteNumber` | required | required | required |
| `policy.policyNumber` | absent | required | required |
| `policy.boundAt` | absent | required | required |
| `policy.issuedAt` | absent | absent | required |
| `premium.snapshotId` | required (draft snapshot) | required | required |
| everything else | required | required | required |

- The quote number is assigned when the quote is created (`Q-AUTO-2026-000417`); the policy
  number at bind (`AUTO-2026-000417`): line, year of binding, six-digit sequence. Uniqueness is
  owned by the running application, not by the document.
- `boundAt` and `issuedAt` are moments in UTC; `effectiveDate`, `expirationDate` and `quoteDate`
  are calendar days. A bind at 23:59 on the 31st is not a date, and the schema keeps the two
  kinds apart.
- `policy.referralReasons` is not empty while an underwriting referral is open; such a policy
  stays a QUOTE and cannot be bound. A bound policy carries an empty list.
- The premium of a quote is a quotation; binding does not recompute it. A change between quote
  and bind is a change of the draft, and the snapshot records the numbers of the moment it was
  exported.
- Between BOUND and ISSUED the data does not change in the pilot. The premium is recomputed
  from the snapshot before issue; a difference above 0.01 blocks issue.

---

## §4 Invariants the schema cannot express

The schema checks shape. These are checked by the domain model and its tests, and an export
happens only after they pass.

| Invariant | Enforced by |
|---|---|
| exactly one party with `NAMED_INSURED`; every `tripDetails.travellerPartyIds` entry names a party of this document | domain model |
| `partyId`, `objectId`, `coverageId` unique inside the document; every `coverages[].objectId`, `limits[].derivedFrom.coverageCode` and `answers[].partyId/objectId` resolves | domain model |
| every coverage code, factor band, limit set, deductible option and question exists in the catalog version named by `policy.catalogVersion` | domain model against the catalog |
| the coverages satisfy the line's validation rules: mandatory coverages present, mutually exclusive coverages not both present, forbidden combinations absent, a coverage's deductible not above its limit | domain model, from catalog data |
| an answer's value matches the `answerType` of its question at `questionVersion`, and every question required at the current status is answered | domain model |
| a limit derived from another coverage carries the resolved percentage of the base coverage's amount, and the base coverage is selected | domain model |
| `effectiveDate < expirationDate`; `quoteDate ≤ effectiveDate`; `boundAt ≤ issuedAt ≤ audit.updatedAt`; `audit.createdAt ≤ updatedAt` | domain model |
| a `DRIVER` party has a date of birth and a licence since-date; a person has a name; an organisation has a legal name | schema (shape) and domain (completeness at bind) |
| `premium.total` equals the rating engine output for these selections, and `rows`, `adjustments`, `net`, `fees`, `tax` reproduce it | domain model — the document is built from the snapshot, it never carries a premium of its own |
| an object whose vehicle is leased or financed has comprehensive and collision cover and a mortgagee/loss payee | domain model |

Referential integrity is by id, and an id is the identity: a re-export keeps every id, and an
importer never recreates an entity because an id looked unusual — that is how duplicates
appear.

---

## §5 Export

- Export is available only for a draft that satisfies §4. Until then the UI lists what is
  missing and the button is disabled: the application does not produce a document a reader
  would have to guess about.
- The `premium` block is the snapshot of the current selections, produced by the rating engine
  at export time. The draft stores no premium, so a stale total cannot be exported.
- Output is deterministic: the same draft exports byte-identically (rows in catalog order,
  factors in declaration order), so two exports are diffable.
- File name: `<policyNumber>.json` when bound or issued, `<policyId>.json` while it is a quote.
- Serialisation is `System.Text.Json` with a source-generated context (trimming-safe, no
  reflection), `camelCase`, two-space indent, `\n` line endings.

---

## §6 Import

An imported file is untrusted input.

1. Parse as JSON. Unparseable → refuse, `document.invalid_json`.
2. Deserialise with unknown members rejected and required members enforced (the strict options of
   `System.Text.Json`). A member the application does not know, a required member that is missing or null, or
   a value of another type than the schema declares → refuse, `document.unknown_member`: the text is not the
   shape of a policy, and the three cases are the same refusal.
3. Check `schemaVersion`: the same major version is accepted; a newer major → refuse,
   `document.schema_version_unsupported`. A minor version with unknown members is refused by
   step 2, which is deliberate: the application does not silently drop data it cannot use.
4. Check `policy.lobCode` and `policy.catalogVersion` against the catalog. Unknown → refuse,
   `document.catalog_unknown`. A policy is never re-rated with a different catalog version.
5. Only then run the §4 invariants. A document that passes the shape and fails an invariant is
   a bug of the writer, not of the reader: refuse it. The draft is rebuilt through the aggregate, so a
   document whose parts cannot be replayed — a party that breaks a rule of bind, a limit above its base —
   is refused with the code of the rule it breaks, or `document.invalid` where no single rule names it.
6. Check the premium: re-rate the selections and compare every row, every adjustment and the totals
   within 0.01. A mismatch → refuse, `document.premium_mismatch`. This is what makes the file a policy
   rather than a picture of one.
7. An imported draft replaces the stored draft of the same `policyId`; a different id is a new
   draft. The store keeps one draft per `policyId` plus the current draft.

---

## §7 Versioning

| Change | schemaVersion | Also required |
|---|---|---|
| A new line of business (a new `objectType` or new coverage codes) | minor (`1.1`) | a catalog version, translations, the details branch of the new object |
| A new optional field in an existing block | minor | a catalog version if the field is line data |
| A renamed or removed field, a changed meaning, a changed required-ness, a changed enum member | major (`2.0`) | an import rule for 1.x and a migration note in this file |

`schemaVersion` sits in the body, not only in a file name, so a document copied into a chat or
a database row still says what it is.

`"2.0"` is the policy file of a registry policy: the status enum gains `CANCELLED` and the file
carries the versions and the journal beside the record. `docs/phase2-domain.md` §11 is normative for
it; a 1.x document is a quote or a policy of phase 1 and is never reinterpreted as a registry file,
and a 2.x file is read only by the reader of the registry.

---

## §8 Checking the schema and the sample

```bash
pip install jsonschema
python3 tools/validate-policy-schema.py
```

The script proves the schema is a valid 2020-12 document, that `docs/policy.sample.json`
validates against it, that the sample's references resolve (unique ids, one named insured, every
coverage priced), that every premium row and the totals reproduce the formula of
`docs/rating-model-v1.md`, and that twenty-six mutation cases and three reference cases behave as
§2–§4 promise. It also prints what it still cannot check, so a green run is not read as a green
domain.

Two schema rules that a reader may expect and will not find, by decision:

- **No `multipleOf: 0.01` on money.** Validators disagree on it for ordinary values (151.42
  fails in some), and a schema that rejects a correct document is worse than no rule. The
  two-decimal rule is enforced by the domain and its tests.
- **No `answerType` on an answer.** The type belongs to the question at its version, in the
  catalog; repeating it in the document would allow the copy and the question to disagree.
