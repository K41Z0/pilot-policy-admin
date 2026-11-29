# Phase 2 domain — the policy registry, versions, endorsements and transactions

Phase 1 ends when a policy is issued. Phase 2 begins there: the issued policy becomes a record in a
**registry**, every later change is an **endorsement** that produces a new immutable **version** of the
policy, every event is a **transaction** in an append-only journal, and the policy can be **cancelled**
without ever being deleted.

This page is normative for the phase-2 domain model, its statuses and its rules. It uses the public
Property & Casualty vocabulary that ACORD standardises — the policy, the policy transaction, the
transaction effective date, new business, endorsement, cancellation, pro-rata premium — and no
client material, no proprietary rating table and no form number.

**Scope boundary.** One policy, one line, one currency, one term: the phase-1 decisions stand. Phase 2
owns the registry, versions, endorsements, the journal and cancellation. It does not own renewal,
reinstatement, rewrite, claims, payments, billing, a named-insured change, multi-line bundles, or any
server. A change that is not one of the endorsement types of §7 is not a phase-2 change.

---

## §1 What phase 2 adds, in one paragraph each

- **The registry.** Every issued policy is listed and stays listed. A quote is a draft; a registry row
  is a contract. The list carries status, term, current version and premium, and can be filtered and
  summarised.
- **The version.** A policy is not edited after issue. An amendment produces the next version: a full
  snapshot of parties, objects, coverages and premium, effective from a date, immutable from the moment
  it is written.
- **The endorsement.** A mid-term amendment: coverages, limits and deductibles; drivers added or
  removed as a batch; the insured object added, removed or changed. The premium is recalculated for the
  whole resulting version, not patched.
- **The transaction.** The journal of the policy: New Business, Endorsement, Cancellation, each with a
  date, a type, a signed premium change and a description. Append-only.
- **The cancellation.** The policy ends before its expiration date and its status becomes `CANCELLED`.
  It remains in the registry, read-only, with its versions and its journal.

---

## §2 Vocabulary

| Term used here | Public concept | Meaning in this application |
|---|---|---|
| **Policy** | the contract of insurance, identified by a policy number | the registry record: identity, line, term, status, cancellation |
| **PolicyVersion** | the state of the policy between two effective dates, produced by a transaction | an immutable snapshot of the policy content and its premium from its effective date |
| **Endorsement** | a mid-term amendment of an in-force policy | the typed detail of an `ENDORSEMENT` transaction: the change items and the version they produced |
| **Transaction** | a policy transaction; ACORD names new business, endorsement, cancellation among others | one journal entry; phase 2 keeps those three |
| **New business** | the transaction that puts a policy in force | the first transaction; it creates version 1 |
| **Cancellation** | the transaction that ends cover before expiration | the last transaction; the policy stays in the registry |
| **Pro-rata** | a charge or refund in proportion to the days of cover | the phase-2 basis for every partial-term amount |
| **Flat cancellation** | cancellation from inception with no charge | a cancellation applied before the term starts; the whole premium is refunded |
| **Change in premium** | the difference a transaction makes to what the policy costs | the signed amount stored on the transaction |
| **Subject of insurance, coverage, limit, deductible, party** | unchanged from phase 1 | the same entities, inside a version |

The status names follow the phase-1 vocabulary: `ISSUED` is the ACORD "active" policy, `CANCELLED` the
one whose cover was ended by a cancellation.

---

## §3 Entities

| Entity | Identity | Owns | Mutable |
|---|---|---|---|
| `Policy` | `policyId` | the registry entry: number, line, catalog version, currency, jurisdiction, term, status, cancellation, current version number | identity, line, currency, jurisdiction, original term and named insured are fixed at issue; status changes once |
| `PolicyVersion` | `versionId` | one full snapshot of the policy content and its premium | never, after creation |
| `Endorsement` | `endorsementId` | the change items, their targets, the reason | never, after it is applied |
| `Transaction` | `transactionId` | the journal entry: sequence, type, dates, signed premium change, description, typed detail | never: append-only |

### 3.1 Policy — the registry record

| Field | Type | Rule |
|---|---|---|
| `policyId` | UUID | the identity; never reused, never changed |
| `policyNumber` | text, `<LINE>-<YEAR>-<SEQUENCE>` | assigned at issue; unique in the registry; never changed |
| `quoteNumber` | text, `Q-<LINE>-<YEAR>-<SEQUENCE>` | kept from phase 1 for traceability |
| `lobCode` | `LOB_AUTO` \| `LOB_PROPERTY` \| `LOB_TRAVEL` | one policy, one line |
| `catalogVersion` | integer ≥ 1 | pinned at issue; the whole term is priced with it |
| `currencyCode` | ISO 4217 | one currency per policy |
| `jurisdictionCode` | ISO 3166-1 alpha-2 | unchanged from phase 1 |
| `policyFormCode` | `HO-2` \| `HO-3` \| `HO-5` | property only |
| `term.effectiveDate` | calendar date | the start of cover |
| `term.expirationDate` | calendar date | the end of cover; after the effective date |
| `boundAt`, `issuedAt` | moment, UTC | the phase-1 moments |
| `status` | `ISSUED` \| `CANCELLED` | see §4 |
| `currentVersionNumber` | integer | the highest `versionNumber`; derivable, stored for the registry row |
| `cancellation` | block or absent | present only when `CANCELLED`: `cancelledAt`, `cancellationEffectiveDate`, `reasonCode`, `reasonText` |
| `createdAt`, `updatedAt` | moment, UTC | audit |

The **named insured** is not duplicated on the policy: the parties live in each version, and the rule
that exactly one party holds `NAMED_INSURED` is checked on every version. The registry row reads the
name from the current version.

### 3.2 PolicyVersion — the immutable state

| Field | Type | Rule |
|---|---|---|
| `versionId` | UUID | identity |
| `policyId` | UUID | the policy it belongs to |
| `versionNumber` | integer, 1 to n | contiguous from 1; one version per number |
| `transactionId` | UUID | the transaction that created it; one version per transaction |
| `effectiveDate` | calendar date | the day this version takes effect |
| `termDays` | integer | `expirationDate − policy.effectiveDate`, the denominator of every ratio |
| `periodDays` | integer | `expirationDate − effectiveDate`, the days this version prices |
| `catalogVersion` | integer | the policy's pinned version; recorded so the snapshot is reproducible |
| `parties` | list | every party in the roles it holds |
| `objects` | list | the insured objects of the line |
| `coverages` | list | the selected coverages with their limits and deductibles |
| `underwriting` | list | the answers to the questions of the catalog version |
| `premium` | block | the full-term rating snapshot plus the amount for this version's period (§9) |
| `createdBy` | text | who applied the change |
| `createdAt` | moment, UTC | when the version was written |

A version has **no status of its own**: it is in force, not yet effective or superseded by a later
version, and those are readings of its effective date, not stored states (§4.4).

### 3.3 Endorsement — the change set

An endorsement is the typed detail of an `ENDORSEMENT` transaction. It records what was asked for; the
resulting version records the state that followed. The before-state of every item is the previous
version, so the endorsement does not copy it.

| Field | Type | Rule |
|---|---|---|
| `endorsementId` | UUID | identity |
| `policyId` | UUID | the policy it amends |
| `transactionId` | UUID | the journal entry that carries it |
| `effectiveDate` | calendar date | the day the change takes effect |
| `reasonCode` | enum, optional | `INSURED_REQUEST` \| `DATA_CORRECTION` \| `UNDERWRITER` \| `OTHER` |
| `reasonText` | text, optional | free text; required for `OTHER` |
| `items` | list, at least one | the change items of §7 |
| `appliedAt` | moment, UTC | when it was applied |

### 3.4 Transaction — the journal entry

| Field | Type | Rule |
|---|---|---|
| `transactionId` | UUID | identity |
| `policyId` | UUID | the policy whose journal this is |
| `sequence` | integer, 1 to n | contiguous from 1; the order of processing |
| `type` | `NEW_BUSINESS` \| `ENDORSEMENT` \| `CANCELLATION` | see §8 |
| `transactionDate` | calendar date | the day the transaction was processed |
| `effectiveDate` | calendar date | the day it takes effect; type-specific (§8.2) |
| `premiumChange` | money, signed | positive charged, negative refunded; computed, never entered |
| `description` | text, non-empty | human-readable, never parsed |
| `versionNumber` | integer or absent | the version the transaction created; absent for `CANCELLATION` |
| `endorsement` | block or absent | required for `ENDORSEMENT` |
| `cancellation` | block or absent | required for `CANCELLATION`: `reasonCode`, `reasonText` |
| `createdAt`, `createdBy` | moment, UTC; text | audit |

### 3.5 Value concepts

- **PolicyTerm** — `effectiveDate` and `expirationDate`, calendar dates, forward.
- **PremiumChange** — a signed amount in the policy currency; positive is charged to the insured,
  negative is refunded. It is a money amount, not a rate.
- **Version period** — derived, never stored: `[version.effectiveDate, next version.effectiveDate)`,
  ending at the expiration date, or at the cancellation effective date when the policy is cancelled.
- **Day count** — calendar days, actual/actual within the policy term: no 30/360, no month
  conventions. A leap day is a day like any other.

### 3.6 Aggregate boundary

The **policy aggregate** is the policy with its versions, its endorsements and its journal. It is the
unit of consistency:

- one applied endorsement writes **one version and one transaction together**; a version without its
  transaction, or a `NEW_BUSINESS`/`ENDORSEMENT` transaction without its version, is not a state the
  application may persist;
- a `CANCELLATION` writes a transaction and the policy's status and cancellation block; it creates no
  version, because the policy content does not change;
- the registry is a **projection** of the aggregates, not a second truth: a row never carries a status
  or a premium the aggregate does not have.

Two rules span policies and therefore live in the application, not in the aggregate: the uniqueness of a
policy number, and a vehicle VIN already insured on another policy that is in force (`Warn`, §10.3).

---

## §4 Statuses

### 4.1 Policy status

| Status | In the registry | Meaning |
|---|---|---|
| `QUOTE` | no | a draft being filled in (phase 1) |
| `BOUND` | no | frozen, not yet issued (phase 1) |
| `ISSUED` | yes | the contract exists and is in the registry |
| `CANCELLED` | yes | cover was ended by a cancellation; terminal |

A quote or a bound policy lives in the draft store, not the registry. Issuing one is the moment it
enters the registry: status `ISSUED`, version 1, and a `NEW_BUSINESS` transaction are written together.

### 4.2 Transitions

| From | To | Trigger | Effect |
|---|---|---|---|
| `QUOTE` | `BOUND` | bind (phase 1) | unchanged |
| `BOUND` | `ISSUED` | issue (phase 1) | registry entry, version 1, `NEW_BUSINESS` |
| `ISSUED` | `ISSUED` | endorsement applied | a new version and an `ENDORSEMENT` transaction; the status does not change |
| `ISSUED` | `CANCELLED` | cancellation | `CANCELLATION` transaction, cancellation block, no version |
| `CANCELLED` | — | — | terminal: no endorsement, no second cancellation, no reinstatement |

`CANCELLED` is the only transition after issue. There is no `EXPIRED`, `SUSPENDED` or `REINSTATED` in
phase 2.

### 4.3 Display readings, not statuses

The registry is read as of a date. Three labels are computed and never stored:

| Reading | Condition |
|---|---|
| **Not yet effective** | `ISSUED` and today < `term.effectiveDate` |
| **In force** | `ISSUED` and `term.effectiveDate` ≤ today < `term.expirationDate` |
| **Term ended** | `ISSUED` and today ≥ `term.expirationDate` |

A term that ends is not a status change: phase 2 does not expire policies, renew them or cancel them
automatically. A policy whose term has ended is still `ISSUED` and still in the registry, read-only in
practice because no endorsement or cancellation is accepted after expiration.

### 4.4 Version readings

| Reading | Condition |
|---|---|
| **Not yet effective** | today < `version.effectiveDate` |
| **In force** | `effectiveDate` ≤ today < the next version's effective date, or the expiration date, or the cancellation effective date, whichever comes first |
| **Superseded** | today ≥ the effective date of a later version of the same policy |

The in-force version is the version with the highest `versionNumber` whose effective date is not after
today. Versions are never edited, voided or deleted; a version that is superseded stays readable.

### 4.5 Endorsement and transaction

Neither has a status. An endorsement is either applied — version and transaction written — or refused
with a rule code and nothing written; there are no stored drafts of endorsements in phase 2. A
transaction is immutable by definition, so a status would have nothing to describe.

---

## §5 The registry

A row is what the list shows; the policy is what opening it shows.

| Row field | Source |
|---|---|
| `policyNumber`, `insuredName`, `lobCode`, `status` | the policy and its current version |
| `issuedAt` | the policy: the moment it entered the registry |
| `effectiveDate`, `expirationDate`, `cancellationEffectiveDate` | the policy |
| `currentVersionNumber` | the policy |
| `versionPremium` | the current version's premium for its period |
| `inForcePremium` | `versionPremium` when the policy is in force, otherwise `0` |
| `writtenPremium` | the sum of the journal's premium changes |
| `refundedPremium` | the sum of the journal's negative changes of a `CANCELLATION` |
| `lastTransactionDate` | the journal |

**Filters and sorting.** Status, line of business, free text over the policy number and the insured
name, and an effective/expiration range; the default order is the policy number, and paging is stable.
The rows can also be read by the first day of cover, by the last transaction and by the moment of
issue — the last one newest first, which is the book as it grew.

**Aggregates.** The registry answers: policies by status; policies by line of business, with the
premium in force of each line; the premium in force (the sum of `inForcePremium`); written premium and
refunded premium over a transaction-date range; the number of cancellations in that range. Every
aggregate is computed from the policies, never stored as a mutable total. The amounts are read in the
currency of the registry — the currency of its lines, of which the catalog publishes one.

**The registry is not a to-do list.** A `CANCELLED` policy remains, with its term, its versions and its
journal; it is read-only. No operation removes a policy, a version, an endorsement or a transaction.
There is no delete anywhere in phase 2.

**A registry, not a draft.** The seeded store ships with several issued policies across the three
lines, at least one of them cancelled, and with at least one policy that has an endorsement history, so
the registry, the version chain and the journal are exercised from the first load. A single draft is
not a registry.

---

## §6 Versions

### 6.1 Creation

| Created by | Version | Effective date |
|---|---|---|
| issue | 1 | `policy.term.effectiveDate` |
| an applied endorsement | previous + 1 | the endorsement's effective date |

A version's effective date is never earlier than the previous version's. Two versions may share a date
— a policy issued and endorsed on the same day — and the higher number is then in force; the lower one
has no period of its own, which is correct: nothing changed between them.

### 6.2 Content

A version is a **full snapshot**, not a delta: parties, objects, coverages with their limits and
deductibles, underwriting answers, and the premium. The entities that did not change keep the identity
they had in the previous version; a new party, object or coverage gets a new id; an id of a removed
entity is never reused. That is what makes a diff between two versions meaningful: the same id is the
same thing, an absent id was removed, an unknown id was added.

### 6.3 Immutability

A version is written once and read for the rest of the policy's life. There is no update, no replace,
no delete, no "correct the last version". A mistake is corrected by a new endorsement that produces the
next version, and both remain visible. The phase-1 rule that a policy is not editable after bind
remains true; phase 2 does not relax it, it adds a way to change the policy without editing it.

### 6.4 Pricing rule

Each version carries the rating snapshot of its own selections for the **full policy term**, and the
amount that applies to its own period. The policy's catalog version is pinned at issue and every version
of the term is rated with it, so a change of tariff mid-term cannot silently reprice coverages nobody
endorsed. A change of rates at renewal is a new policy term, outside phase 2.

The full-term snapshot is what makes the version reproducible: the same catalog, the same selections
and the same term produce the same rows, and the period amount is one rounding of its total (§9).

### 6.5 The current version

`currentVersionNumber` is the highest number, and a policy always has at least version 1. No version
is future-dated by an endorsement: a change takes effect the day it is applied. Version 1 takes effect
on the policy's effective date, which may be later than the issue date; the current version is the last
one written. Versions after a cancellation do not exist.

---

## §7 Endorsements

### 7.1 The change types

| Change type | Actions | Target | Examples |
|---|---|---|---|
| `COVERAGE` | `ADD`, `REMOVE` | a coverage code | add towing and assistance; remove rental reimbursement |
| `LIMIT` | `ADD`, `REMOVE`, `MODIFY` | a limit of a coverage | raise property damage from 100,000 to 200,000; add a medical limit; drop an extra limit |
| `DEDUCTIBLE` | `ADD`, `REMOVE`, `MODIFY` | a deductible of a coverage | lower the collision deductible from 500 to 250 |
| `DRIVER` | `ADD`, `REMOVE` | a party holding the `DRIVER` role | add two named drivers in one endorsement; remove one |
| `OBJECT` | `ADD`, `REMOVE`, `MODIFY` | an insured object | replace the vehicle; correct a VIN; change the sum insured of a dwelling; change the dates of a trip |

An item carries `changeType`, `action`, `targetId` and a human `description`. A `MODIFY` and a `REMOVE`
name an id that exists in the previous version; an `ADD` carries the new id and the full new entity is
in the resulting version. The before-state is the previous version; it is not copied into the item.

### 7.2 The batch

A batch is **one endorsement with several items of the same or different types**, and it is atomic: all
items apply or none does. Adding two drivers is one endorsement, one version, one rating run, one
transaction and one change in premium — not two of each. The application does not split a batch into
several transactions; the resulting version is validated as a whole.

### 7.3 What an endorsement may not change

An endorsement changes the policy content, not the contract's identity:

- `policyId`, `policyNumber`, `quoteNumber` — never;
- `lobCode`, `currencyCode`, `jurisdictionCode`, `policyFormCode` — never;
- the original term (`effectiveDate`, `expirationDate`) — never: a term change is a new policy;
- the named insured — not in phase 2: the party in the `NAMED_INSURED` role is fixed at issue;
- `catalogVersion` — pinned; a version is rated with the policy's catalog version;
- an earlier version or transaction — immutable;
- the cancellation — not reversible.

### 7.4 Validation of the resulting version

The version produced by an endorsement is a policy in the `ISSUED` state, and it is validated with the
phase-1 rules at that status before it is written. The first blocking finding refuses the endorsement
and nothing is stored: the mandatory coverages, the limits and deductibles the catalog publishes, the
driver completeness, the answers the line requires, the single party in the `NAMED_INSURED` role and
the presence of at least one insured object all still hold. The finding keeps its phase-1 code;
`endorsement.version_invalid` is used only when no single phase-1 rule names the failure.

Two phase-2 rules are added on top:

- an auto policy keeps **at least one `DRIVER`** — removing the last driver is refused, because the
  line prices on the driver;
- every policy keeps **at least one insured object** — removing the last one is refused, because it
  would leave a policy that insures nothing.

A vehicle added by an endorsement whose VIN is already insured on **another policy in force** is a
`Warn`, not a refusal: the same warning phase 1 raises inside one policy. The aggregate cannot see
other policies, so the application raises it.

### 7.5 The premium

The premium is recalculated for the **whole resulting version**, from its full set of selections, and
then reduced to the version's period (§9). It is not a delta price for the changed item: adding a young
driver changes the factors of coverages nobody touched, and a delta price could not reproduce the
number the rating engine gives for the resulting policy. The transaction records the difference between
the new version's amount and the unearned part of the previous version's amount.

### 7.6 After it is applied

An applied endorsement is immutable. The version chain and the journal show what happened and in which
order; a correction is a new endorsement, which may restore the previous state. An endorsement never
removes the previous version or transaction.

---

## §8 Transactions

### 8.1 Types

| Type | Written when | Version | `premiumChange` |
|---|---|---|---|
| `NEW_BUSINESS` | the policy is issued | 1 | `+P1`, the whole premium |
| `ENDORSEMENT` | an endorsement is applied | previous + 1 | `Pn − U(n−1, e(n))` |
| `CANCELLATION` | the policy is cancelled | none | `−U(n, c)`: the refund, negative |

`P(n)` is version *n*'s premium for its period, `U(n, t)` the unearned premium of version *n* at date
*t*, `e(n)` version *n*'s effective date and `c` the cancellation effective date; all are defined in
§9.

One policy has exactly one `NEW_BUSINESS`, as its first transaction, and at most one `CANCELLATION`,
as its last. No transaction follows a cancellation.

### 8.2 Dates

- `NEW_BUSINESS`: `transactionDate` is the issue date; `effectiveDate` is the policy's effective date.
  A policy may be issued before its cover starts.
- `ENDORSEMENT`: `transactionDate` and `effectiveDate` are the day the endorsement is applied; the
  resulting version has the same effective date. Back-dated and future-dated endorsements are not
  modelled in phase 2 (open question, §13.2).
- `CANCELLATION`: `transactionDate` is the day it is processed; `effectiveDate` is the later of that
  day and the policy's effective date. A cancellation processed before cover starts takes effect at
  inception and refunds the whole premium — a **flat cancellation**. The status becomes `CANCELLED` when
  the cancellation is processed, in both cases: the effective date says when cover ends, not when the
  record changes.

Transaction dates never go backwards: the journal is in processing order and `sequence` is its truth.

### 8.3 The journal as a table

The journal of a policy is readable as a table: sequence, date, type, premium change, description, and
the version it produced. The description is written for a person ("Added drivers: A. Ozols,
J. Bērziņš"); the machine-readable detail is the endorsement's items, or the cancellation's reason.

### 8.4 Append-only

A transaction is never updated or deleted. A cancellation is not undone by editing it; the record says
the policy was cancelled, and it stays true. Corrections of a wrong amount are impossible by design:
the amount is derived from the version, and a wrong version is corrected by a new version, which
produces its own transaction with its own signed amount.

---

## §9 Premium across versions

### 9.1 The amounts

The rating engine prices a full term: its output is a snapshot whose rows, net, fees, tax and total add
up. Phase 2 never re-rates a partial term and never invents a partial rate. It takes the full-term
total of a version's selections and applies the ratio of the days the version prices to the days of the
term.

```text
termDays         = expirationDate − policy.effectiveDate          (the denominator)
periodDays(n)   = expirationDate − version(n).effectiveDate
P(n)            = round(S(n).total × periodDays(n) / termDays)

U(n, t)         = round(P(n) × (expirationDate − t) / periodDays(n))     e(n) ≤ t < expiration
```

`S(n)` is the rating snapshot of version *n*'s selections for the full policy term. `round` is
`Math.Round(x, 2, MidpointRounding.AwayFromZero)`, as in the rating model; it is applied once to each
stored amount, never in the middle of a ratio.

The **version premium** `P(n)` is the price of cover from the version's effective date to the end of the
term. It is not a monthly amount and not the premium earned in a period.

### 9.2 The changes

```text
change(NEW_BUSINESS)  =  P(1)
change(ENDORSEMENT n) =  P(n) − U(n−1, e(n))
change(CANCELLATION)  = −U(n, c)
```

The endorsement change refunds the unearned part of the previous version's premium and charges the new
version for the remaining term; the two amounts are each rounded, and the change is their difference.
That difference can be one cent away from the rounded delta of the rate change — the journal still adds
up, which is the property that matters. The cancellation refund is the unearned premium of the current
version at the cancellation date.

A **flat cancellation** is the same formula: processed before the term starts, it takes effect at
`policy.effectiveDate`, so `U(1, effectiveDate) = P(1)` and the whole premium is refunded.

### 9.3 The readings

| Reading | Definition |
|---|---|
| **Written premium** | the sum of `premiumChange` over the journal, to a date |
| **Unearned premium** | `U(current version, asOf)`; zero after cancellation and after expiration |
| **Earned premium** | written premium minus unearned premium |
| **In-force premium** | the current version's `P(n)` when the policy is in force, otherwise `0` |

Earned premium is a reading, not a stored figure: every amount is rounded once, so an earned-by-period
report may differ from written-minus-unearned by cents. The journal and the stored premiums are the
truth; a report is a view of them.

### 9.4 Worked example

An auto policy, `AUTO-2026-000417`, currency EUR, term 2026-01-01 to 2027-01-01: 365 days. Issued on
2025-12-20. Full-term premiums are the engine's totals for the selections of each version.

| Version | Effective | Days to expiry | Full-term total | `P(n)` |
|---|---|---|---|---|
| 1 — one vehicle, one driver | 2026-01-01 | 365 | 600.00 | **600.00** |
| 2 — two drivers added (one batch) | 2026-04-01 | 275 | 720.00 | **542.47** |
| 3 — property damage limit raised | 2026-07-01 | 184 | 750.00 | **378.08** |

| Sequence | Date | Type | Version | Computation | `premiumChange` |
|---|---|---|---|---|---|
| 1 | 2025-12-20 | `NEW_BUSINESS` | 1 | `P1` | **+600.00** |
| 2 | 2026-04-01 | `ENDORSEMENT` | 2 | `542.47 − round(600.00 × 275/365 = 452.05)` | **+90.42** |
| 3 | 2026-07-01 | `ENDORSEMENT` | 3 | `378.08 − round(542.47 × 184/275 = 362.96)` | **+15.12** |
| 4 | 2026-10-01 | `CANCELLATION` | — | `−round(378.08 × 92/184 = 189.04)` | **−189.04** |

Readings before the cancellation (at 2026-08-01): written premium `705.54`, unearned
`round(378.08 × 153/184 = 314.38)`, earned `391.16`. At the cancellation: written `516.50`, unearned
`0.00`, earned `516.50`.

The pure pro-rata of the second change would be `round((720.00 − 600.00) × 275/365) = 90.41`; the
journal records `90.42` because each version premium is rounded on its own. Both are defensible; only
one can be stored, and the journal must add up, so the difference of the stored amounts wins. A test
asserts the three version premiums, the four journal amounts and the identity
`written = earned + unearned` to the cent.

A flat cancellation example: a policy effective 2026-05-01, issued 2026-04-15, cancelled 2026-04-20.
The cancellation takes effect on 2026-05-01, the refund is the whole `P(1)` and the written premium is
`0.00`.

---

## §10 Rules

Every rule has a stable code, a level and a holder. `Block` refuses the operation and writes nothing;
`Warn` is reported and does not refuse. A code is also the key of the user-facing message, as in phase
1. The codes of the phase-1 rules are reused unchanged where a version is validated. The holder is the
type that refuses — the aggregate (`Policy`, `Version`, `Endorsement`), the journal, the store or the
application — and when more than one rule refuses the same request, the first in this order is
returned.

### 10.1 The policy and the registry

| Code | Level | Rule | Held by |
|---|---|---|---|
| `policy.status_invalid` | Block | a transition not in the table of §4.2; `CANCELLED` is terminal | Policy |
| `policy.not_issued` | Block | an endorsement on a policy whose status is not `ISSUED` | Policy |
| `policy.not_in_force` | Block | an endorsement when the term has not started or has ended; a cancellation when the term has ended | Policy |
| `policy.immutable` | Block | a change to the identity, line, currency, jurisdiction, form, original term or named insured outside §7.3 | Policy |
| `policy.not_deletable` | Block | a delete of a policy, version, endorsement or transaction; the store has no delete | Store |
| `policy.number_duplicate` | Block | a policy number already present in the registry | Application |
| `policy.registry_incomplete` | Block | a registry policy without version 1, or without exactly one `NEW_BUSINESS` as its first transaction | Application |
| `policy.not_found` | Block | opening a `policyId` the registry does not hold (phase-1 code) | Application |

### 10.2 The version

| Code | Level | Rule | Held by |
|---|---|---|---|
| `version.number_invalid` | Block | a number that is not the previous number plus one, or that already exists | Policy |
| `version.effective_date_invalid` | Block | version 1 with an effective date other than the policy's; a later version earlier than the previous one, or outside the term | Policy |
| `version.content_incomplete` | Block | a missing block: no party in the `NAMED_INSURED` role, no object, no coverage, no premium snapshot | Version |
| `version.immutable` | Block | an update, replace or delete of a stored version | Store |
| `version.catalog_mismatch` | Block | a catalog version other than the policy's pinned version | Version |
| `version.premium_mismatch` | Block | `P(n)` not equal to `round(S(n).total × periodDays/termDays)`, or `periodDays` not equal to `expirationDate − effectiveDate` | Version |
| `version.current_invalid` | Block | no version at all, or `currentVersionNumber` not the highest number | Policy |

### 10.3 The endorsement

| Code | Level | Rule | Held by |
|---|---|---|---|
| `endorsement.empty` | Block | an endorsement with no items | Endorsement |
| `endorsement.item_invalid` | Block | an unknown change type or action; a `MODIFY`/`REMOVE` target absent from the previous version; an `ADD` with an id that exists or was used before; a coverage, limit set or deductible the catalog does not publish | Endorsement |
| `endorsement.duplicate_target` | Block | the same target twice in one endorsement | Endorsement |
| `endorsement.field_forbidden` | Block | an item that would change a field of §7.3 | Endorsement |
| `endorsement.effective_date_invalid` | Block | an effective date other than the day the endorsement is applied, or outside the term, or before the current version's effective date | Endorsement |
| `endorsement.version_invalid` | Block | the resulting version fails a rule of §7.4 that no phase-1 code names | Endorsement |
| `endorsement.immutable` | Block | an edit or reversal of an applied endorsement | Store |
| `driver.last_removed` | Block | an auto policy would keep no `DRIVER` party | Endorsement |
| `object.last_removed` | Block | a policy would keep no insured object | Endorsement |
| `object.vin_already_insured` | **Warn** | the VIN of an added vehicle is insured on another policy in force | Application |

### 10.4 The transaction

| Code | Level | Rule | Held by |
|---|---|---|---|
| `transaction.immutable` | Block | an update or delete of a stored transaction | Store |
| `transaction.sequence_invalid` | Block | a sequence that is not the previous plus one, or that already exists | Journal |
| `transaction.type_invalid` | Block | an unknown type; a `NEW_BUSINESS` that is not first or is repeated; a `CANCELLATION` that is not last; an `ENDORSEMENT` without its endorsement detail; a `CANCELLATION` without its reason | Journal |
| `transaction.field_missing` | Block | a missing transaction date, type, effective date, premium change, or an empty description | Journal |
| `transaction.date_invalid` | Block | a `transactionDate` earlier than the previous transaction's; an effective date that does not match the type (§8.2) | Journal |
| `transaction.premium_mismatch` | Block | a `premiumChange` that is not the formula of §9.2 | Journal |
| `transaction.after_cancellation` | Block | any transaction after a `CANCELLATION` | Journal |
| `transaction.orphan` | Block | a version without its transaction, or a `NEW_BUSINESS`/`ENDORSEMENT` transaction without its version | Store |

### 10.5 The cancellation

| Code | Level | Rule | Held by |
|---|---|---|---|
| `cancellation.already_cancelled` | Block | a second cancellation of the same policy | Policy |
| `cancellation.reason_invalid` | Block | a reason outside the list, or `OTHER` without a text | Cancellation |
| `cancellation.refund_mismatch` | Block | a `premiumChange` that is not `−U(n, c)` | Journal |

### 10.6 What phase 1 already holds

The endorsement's resulting version is validated against the phase-1 rules at `ISSUED`, and those codes
are returned unchanged: `coverage.mandatory_missing`, `coverage.requirement_unmet`,
`coverage.limit_unknown`, `deductible.unknown`, `object.details_missing`, `party.driver_incomplete`,
`answer.missing`, `answer.coverage_missing`, `policy.term_invalid` and the rest. Phase 2 adds no second
copy of those rules; it calls them.

---

## §11 The policy document in phase 2

A policy file is the document of a registry policy: identity, status, cancellation, versions and
transactions. The status enum gains `CANCELLED` and the history blocks are added, which by the phase-1
versioning table is a **major** change: `schemaVersion` becomes `"2.0"`.

```json
{
  "schemaVersion": "2.0",
  "policy": {
    "policyId": "…", "policyNumber": "AUTO-2026-000417", "quoteNumber": "Q-AUTO-2026-000417",
    "lobCode": "LOB_AUTO", "catalogVersion": 1, "currencyCode": "EUR",
    "jurisdictionCode": "LV", "status": "CANCELLED", "currentVersionNumber": 1,
    "term": { "effectiveDate": "2026-01-01", "expirationDate": "2027-01-01" },
    "boundAt": "…", "issuedAt": "…",
    "cancellation": { "cancelledAt": "…", "cancellationEffectiveDate": "2026-10-01",
                      "reasonCode": "INSURED_REQUEST", "reasonText": "…" }
  },
  "versions": [
    {
      "versionId": "…", "versionNumber": 1, "effectiveDate": "2026-01-01",
      "termDays": 365, "periodDays": 365, "catalogVersion": 1,
      "parties": [], "objects": [], "coverages": [], "underwriting": [],
      "premium": { "fullTerm": { "rows": [], "adjustments": [], "net": 0, "fees": 0,
                                 "taxRate": 0, "tax": 0, "total": 600.00 },
                   "versionPremium": 600.00 },
      "createdBy": "…", "createdAt": "…"
    }
  ],
  "transactions": [
    {
      "transactionId": "…", "sequence": 1, "type": "NEW_BUSINESS",
      "transactionDate": "2025-12-20", "effectiveDate": "2026-01-01",
      "premiumChange": 600.00, "description": "New business — auto",
      "versionNumber": 1, "createdAt": "…", "createdBy": "…"
    },
    {
      "transactionId": "…", "sequence": 2, "type": "CANCELLATION",
      "transactionDate": "2026-10-01", "effectiveDate": "2026-10-01",
      "premiumChange": -151.23, "description": "Cancelled at the insured's request",
      "cancellation": { "reasonCode": "INSURED_REQUEST", "reasonText": "…" },
      "createdAt": "…", "createdBy": "…"
    }
  ]
}
```

- A version carries the phase-1 blocks — parties, objects, coverages, underwriting, premium — and no
  identity or status of its own: those are the policy's.
- `premium` keeps the full-term snapshot (`fullTerm`, the phase-1 block) and adds the period amount;
  the document does not carry a per-row proration, because a second rounding point would break the sum.
- An `ENDORSEMENT` transaction carries `endorsement` with its items; a `CANCELLATION` carries
  `cancellation` with its reason. Dates are calendar days, moments are UTC, as in phase 1.
- Reading a policy file is as strict as the phase-1 import: unknown members rejected, the version chain
  and the journal replayed in order, every stored premium re-derived and compared, and a file that does
  not replay is refused. The format is versioned; a 1.x document is still a phase-1 draft or policy
  document and is not silently reinterpreted as a 2.0 registry file.
- How the store lays the file out is the architecture's decision: versions and transactions may live
  under separate keys, but they are written together and the policy file is their single format.

---

## §12 Operations the domain implies

| Operation | Input | Result |
|---|---|---|
| List policies | the registry query: status, line, text, term range, paging | rows and aggregates of §5 |
| Open policy | `policyId` | the aggregate: policy, versions, journal, endorsements |
| Apply endorsement | `policyId`, items, effective date, reason | a new version and an `ENDORSEMENT` transaction, atomically, or the first blocking finding |
| Cancel policy | `policyId`, date, reason | the policy set to `CANCELLED` and a `CANCELLATION` transaction, atomically, or the finding |
| Read the journal | `policyId`, date range | the transactions of §8 |
| Read the registry summary | the same query as the list | the aggregates |

Every mutation is one aggregate at a time and returns a result with a stable code; no operation deletes
anything, and none edits a version or a transaction.

---

## §13 Decisions and open questions

### 13.1 Decisions taken here

| Decision | Reason |
|---|---|
| A change is a new version, never an edit | The audit trail is the product; an edited policy cannot be explained to an insured or an auditor |
| An endorsement re-rates the whole version | A driver or an object changes the factors of coverages nobody touched; a delta price would not reproduce the engine's number |
| The premium is pro-rated by days over the full-term amount | The engine prices a full term; a partial term is a ratio of it, and the ratio is reproducible |
| The change is the difference of two rounded amounts | The journal must add up; a pure rate delta and a journal of stored amounts cannot both be exact |
| Round once per stored amount, and accept the cent | Same reason as phase 1: a document a reader can add up |
| The catalog version is pinned at issue | A policy's price stays reproducible; a tariff change never reprices coverages nobody endorsed |
| A cancellation writes a transaction, not a version | Cover ends; the content of the policy does not change |
| A cancelled policy stays, read-only | A registry records contracts; financial history must remain readable |
| Endorsements take effect the day they are applied | Keeps the version chain linear and the refund arithmetic unambiguous |
| No endorsement fee in phase 2 | A fee is catalog data; adding an endorsement fee is a catalog change, not a domain change |
| The policy aggregate is the consistency unit | One version and its transaction are written together; the registry is a projection |

### 13.2 Open questions for the owner

The document takes a working default for each so the implementation is not blocked; the answer may
change one rule and its tests, not the model.

1. **Cancellation refund basis: pro-rata (default) or short-rate?** Pro-rata refunds the unearned days;
   short-rate keeps a penalty and is a different formula in §9.2 and `cancellation.refund_mismatch`.
2. **May an endorsement be back-dated or future-dated?** The default is no: it takes effect the day it
   is applied. Allowing it adds version ordering, a future version that a cancellation must not strand,
   and a rule for a change dated before the current version.
3. **Which catalog version prices an endorsement: the one pinned at issue (default) or the one current
   on the endorsement date?** The pinned version keeps a mid-term change from repricing untouched
   coverages; the current version follows the tariff but makes the policy's price a moving target.
