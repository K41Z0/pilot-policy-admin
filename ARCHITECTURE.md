# Pilot Policy Admin — Architecture

The constitution of this repository. Every rule below that a test can hold is held by
`tests/PilotPolicyAdmin.Architecture.Tests`: **a rule not covered by a test is not a rule.**
The rules that no test can carry are named in §8.4 instead of being quietly left out.
Changing a rule means changing this file and the test in the same pull request — never
silencing the test.

> **Status: phase 1 as built, phase 2 as designed into it.** The sections below describe the solution in
> the repository; §10 is the registry, the versions and the journal that phase 2 adds to it. The rules that
> arrive with the code they describe are named in §8.2.

---

## §1 What this application is

A **policy administration application for one insurance line at a time**: a person is quoted,
the risk is described, coverages, limits and deductibles are chosen, underwriting questions
are answered, the premium is rated, and the policy is bound and issued — ending in a canonical
JSON document of the policy. From the issue onward the policy is administered: it is a record in
a registry, it is amended by endorsements that write new versions of it, it is cancelled without
being deleted, and every event is an entry in its journal (§10).

**Owns:** the policy draft and its lifecycle (`quote → bound → issued`), the registry of issued
policies, the versions of a policy, endorsements, cancellation, the transaction journal, the line
catalog (coverages, factors, questions, tariff tables), rating, validation of a policy against its
line, the policy document, its UI, its translations.

**Does not own:** identity and login, payment, billing, claims, renewals, reinstatement, bundles,
PDF or any other printable output, and any server. There is no backend in this repository and no
database.

1. It is a **client-only** application: Blazor WebAssembly, published as static files to
   GitHub Pages. Nothing may require a server at runtime — no API call, no server-side
   rendering, no database.
2. **Every port has a mock implementation now and a real one later.** `Infrastructure.Mock`
   is a set of adapters, not a test double scattered through the UI: replacing it with a
   backend client must change neither `Application` nor `UI` (§4.3, §10.2).
3. **Lines are data.** The core knows the shape of a line, not the lines themselves. Adding a
   line is a configuration and translations, not an edit of the engine or the wizard (§5).
4. **The premium is derived, never stored.** The draft holds selections; the number shown and
   the number exported are the same engine output, computed at that moment (§4.9). An issued
   policy stores the premium of each version, because a version is an immutable record of what
   the contract cost — and that number is computed by the domain from the snapshot, never
   entered (§10.4).
5. **One policy, one line, one currency, one document.** Bundles, mid-term changes of the term,
   currency conversion and renewal are out of scope by decision, not by omission (§9). A mid-term
   change of the content is an endorsement and is in scope (§10).
6. **Nothing is deleted.** A policy, a version, an endorsement and a transaction are records; a
   cancelled policy is read-only, not gone (§10.6).

---

## §2 Layers and projects

Dependencies point inward. Nothing points sideways into an adapter and nothing points at the
host.

```text
                PilotPolicyAdmin.UI            (Blazor WebAssembly; composition root in Program.cs)
                 │              │
                 │              └──────────►   PilotPolicyAdmin.Infrastructure.Mock
                 ▼                                  │  (line catalog, draft store, registry, clock, numbers)
        PilotPolicyAdmin.Application  ◄─────────────┘
                 │
                 ▼
        PilotPolicyAdmin.Domain
```

| Project | Owns |
|---|---|
| `PilotPolicyAdmin.Domain` | Entities, value objects, the line contract, the rating engine, the policy rules, the registry aggregate and its arithmetic (§10.4). No framework, no serialization attributes, no IO. |
| `PilotPolicyAdmin.Application` | Use cases of the draft and of the registry, the ports they need, the policy documents (wire models, builders, readers, serializer contexts). No Blazor, no JS, no infrastructure. |
| `PilotPolicyAdmin.Infrastructure.Mock` | Implementations of the ports: line catalog, draft store (localStorage), registry store (localStorage), clock, policy numbers. No business rules beyond the ones the store itself owns — no delete, no duplicate number (§10.6). |
| `PilotPolicyAdmin.UI` | Blazor pages and components, the wizard, the side-panel premium, translations, theme and layout. `Program.cs` is the only composition root. |
| `tests/PilotPolicyAdmin.Domain.Tests` | Policy rules, rating engine and the registry arithmetic, exact expected values. |
| `tests/PilotPolicyAdmin.Application.Tests` | Use cases and document building against in-test fakes, including the round trip of the phase-2 policy file. |
| `tests/PilotPolicyAdmin.Architecture.Tests` | §4. One test per rule, citing it. |
| `tests/PilotPolicyAdmin.UI.Tests` | bUnit: the critical path through the wizard, JSON view, language switch, and the localStorage adapters. |

Phase 2 adds **no project**. The registry is another use of the same four layers, and a fifth
project would only move the ports, the aggregate or the adapter out of the layer that owns them.

---

## §3 Inside the layers

3.1 One folder per concern, no folder for a single type:

```text
src/PilotPolicyAdmin.Domain/
    Common/       Result, Error, ErrorCode
    Policies/     Policy, PolicyStatus, PolicyForm, PolicyNumberFormat, PolicyRuleCodes, Party,
                  InsuredObject (Vehicle, PropertyLocation, Trip), Coverage, Limit, Deductible,
                  UnderwritingAnswer, PolicyValidator, PolicyIssue, PolicyValidationReport
    Lines/        LineDefinition, CoverageDefinition, CoverageRequirement, Rate, LimitSet,
                  DeductibleOption, FactorDefinition, QuestionDefinition, FeeDefinition
    Rating/       RatingRequest, PremiumRow, PremiumSnapshot, RatingEngine, RatingErrors
    Registry/     IssuedPolicy, PolicyVersion, PolicyContent, PolicyTransaction, PolicyAggregate,
                  Endorsement, EndorsementItem, PolicyCancellation, PolicyTerm, PremiumPeriod,
                  PolicyReading, RegistryRuleCodes
src/PilotPolicyAdmin.Application/
    Abstractions/ ports (ILineCatalog, IPolicyDraftStore, IPolicyRepository, ITransactionRepository,
                  IRatingService, IPolicyNumberGenerator, IClock)
    Policies/     use cases of the draft lifecycle
    Registry/     use cases of the registry, the queries they answer and the requests they take
    Documents/    PolicyDocument and the phase-2 PolicyFileDocument + their builders, readers and
                  serializer contexts
    DependencyInjection.cs
src/PilotPolicyAdmin.Infrastructure.Mock/
    LineCatalog/  the three lines, as typed configuration
    DraftStore/   localStorage adapter (JS interop), serialized documents only
    Registry/     localStorage adapter of the registry and the journal (JS interop), policy files only
    Runtime/      SystemClock, PolicyNumberGenerator
    DependencyInjection.cs
src/PilotPolicyAdmin.UI/
    Pages/        Home, Wizard, Policy (JSON view), Registry, PolicyDetails, Overview
    Components/   step components, coverage cards, premium panel, language switch, registry table
    Services/     WizardSession (current draft id), Localizer helpers
    Resources/    Ui.en.resx, Ui.ru.resx, LineLabels.en.resx, LineLabels.ru.resx
    Program.cs    composition root
```

3.2 The **shared kernel is small**: `Domain/Common` holds `Result`, `Error` and the error-code
shape. Money is a `decimal` with the policy's currency, not a separate type: one currency per
policy is a rule of the policy, and a `Money` struct would only carry the same currency in every
arithmetic operation. Everything else lives next to the use case or entity it serves. A new
shared-kernel type is a deliberate change to this section.

3.3 The **document wire model** (`Application/Documents`) is the only place with serialization
attributes. `Domain` types carry none, so the export format can change without touching an
entity and an entity can change without silently changing the export.

3.4 **Ports** live in `Application/Abstractions` and are implemented in `Infrastructure.Mock`
(or by a test fake). `Domain` declares no port. The UI never implements a port.

---

## §4 Dependency rules

**Layers**

4.1 `Domain` references no project and no framework package: BCL only. No Blazor, no
`Microsoft.AspNetCore.*`, no `Microsoft.JSInterop`, no `System.Text.Json`, no DI container, no
logging, no MudBlazor.

4.2 `Application` references `Domain` and the BCL, plus
`Microsoft.Extensions.DependencyInjection.Abstractions` for its `AddApplication`. Nothing else:
no Blazor, no JS interop, no `Infrastructure.Mock`, no UI, no component library.

4.3 `Infrastructure.Mock` references `Application` and `Domain`, plus
`Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.JSInterop` (the draft
store is the browser's `localStorage`). It must not reference `UI`, Blazor components or
MudBlazor, and it implements the ports of `Application/Abstractions` — it never declares new
ones.

4.4 `UI` references `Application`, `Domain`, `Infrastructure.Mock`, Blazor and MudBlazor.
`Program.cs` is the only type that may name `Infrastructure.Mock`: every other type of the
assembly is tested for a dependency on that namespace.

4.5 No project references a test project. `Domain.Tests` references `Domain` only;
`Application.Tests` references `Application` and `Domain` and uses fakes of its own, never
`Infrastructure.Mock` — that is how the ports are proven sufficient; `UI.Tests` references
`UI`; `Architecture.Tests` references everything in order to inspect it.

4.6 `Application` and `Domain` must not reference `Infrastructure.Mock`, and no type outside
`Program.cs` may construct an adapter by hand. Composition is registration, and registration
is in `Program.cs`.

**Use cases**

4.7 A use case is a `sealed` class in `Application/Policies` or `Application/Registry` with one public
method and its ports injected through the constructor. It returns `Result<T>` with a stable error code and
holds no state between calls.

4.8 A use case never touches `IJSRuntime`, `HttpClient`, `localStorage`, a component, or a
`NavigationManager`. Anything that is a browser capability is behind a port.

4.9 Rating is a pure function of a line definition and a rating request: no clock, no IO, no
randomness, no dependency on the current draft. It lives in `Domain/Rating` and its output —
`PremiumSnapshot` — is the only source of every premium number the UI shows and the document
records.

**Policy document**

4.10 The document is built by `Application/Documents` from the draft; the builder is
deterministic and does not read the clock (moments come from `IClock`, passed in).
4.11 Serialization is `System.Text.Json` with a source-generated context. No reflection-based
serialization and no third-party JSON library — a WebAssembly payload trimmed for size cannot
afford either.

**UI**

4.12 A component renders; it does not compute. Premium, totals, validation results and status
transitions come from a use case or from the domain types it returns. Formatting (currency,
dates, plural forms) is the only arithmetic a component may do.

4.13 Every user-visible string comes from a resource (`Resources/*.resx`), keyed by code.
Components contain no English or Russian literal. Line and coverage labels are translated by
code, so a new line needs translations, not components.

4.14 Errors are shown from their code: the UI maps `Error.Code` to a resource key. An
exception message is never shown to the user and never parsed by the UI.

**The registry**

4.15 The **aggregate is the write unit**. `IPolicyRepository` takes a `PolicyAggregate` — the
record, its versions and its journal — and no port offers to append a version, an endorsement or a
transaction on its own: one endorsement writes one version and one transaction together, and a port
that could write one without the other would make that promise unkeepable (§10.1).
4.16 The registry ports are **asynchronous**. `localStorage` answers in the same browser turn and the
mock returns a completed task, but the contract a real backend implements cannot be synchronous in a
browser, and the UI awaits either way (§10.2). The draft store of phase 1 stays synchronous: it keeps
documents in the browser's storage and has no other implementation.
4.17 **The domain derives every amount.** A version premium, a change and a refund are computed by
`PremiumPeriod` from the snapshot, the term and the days; a stored version or transaction is checked
against the same formulas when it is read back, so an edited file is refused rather than believed
(§10.4, §10.5).
4.18 **Nothing is deleted.** No port of the application declares a delete, at any layer, and the store
refuses a write that would drop a version or a journal entry (§10.6). A cancelled policy is a record
that stays.
4.19 **A version is validated by replaying it.** The resulting content of an endorsement is rebuilt as
the phase-1 draft at the issued status and validated with the phase-1 rules, so a version that no
draft could reach is refused with the code of the rule it breaks (§10.3).

---

## §5 Lines of business are data

5.1 A line is a catalog entry (`docs/rating-model-v1.md` §4): coverages with their rate, exposure
basis, limit sets and deductible options; factors with their bands and the coverages they price;
the underwriting questions with their effects; a minimum premium, fees, a tax rate; and a
version. Everything that decides a price is data in that catalog.

5.2 The three pilot lines are `LOB_AUTO`, `LOB_PROPERTY` and `LOB_TRAVEL`, held as typed C#
configuration in `Infrastructure.Mock/LineCatalog`. Typed rather than a JSON file: rates and
limits are money, the compiler checks that a limit set is complete and an amount is a `decimal`,
and a misspelt coverage code is a build error rather than a quote that fails at the counter. The
*provider* is the extension point — moving the catalog to embedded JSON later changes
`ILineCatalog`'s implementation only.

5.3 A catalog version is immutable once a policy exists against it. A tariff change is a new
version; the policy records the version that priced it, so it can always be reproduced.

5.4 The catalog is validated when it loads: a multiplier ≤ 0, a band gap or overlap, a derived
limit whose base coverage is not selected, an amount with more than two decimals, an included
option that does not exist — the line does not load (`rating.config_invalid`). A broken tariff
must fail at startup, never at the first quote.

5.5 Adding a line means: a catalog entry, translations for its labels, a branch of the document
schema for its object details (`schemaVersion` minor — `docs/policy-document.md` §7), and rating
tests for its numbers. No change in `Domain/Rating`, `Application` or `UI`.

---

## §6 The premium and the policy document

6.1 The premium is computed per selected coverage and summed: the rate applied to the exposure,
times the factors that price that coverage, times the loadings of the chosen limit and
deductible; then the line minimum, the fees and the tax. The normative description — the
formula, the order of operations, the rounding points, the error codes, the expected values —
is `docs/rating-model-v1.md`, and that document and this one are changed together. The product
statement *base tariff × line factors + correction for limits and deductible* is the same
formula: the correction is the loading of the rated base by the chosen limit and deductible
(`docs/rating-model-v1.md` §1).

6.2 The exported document is `docs/policy-schema-v1.json` (JSON Schema 2020-12) with
`schemaVersion: "1.0"`. It carries the full policy: identity and status, line code and catalog
version, currency and term, parties in their roles, insured objects with their line-specific
details, selected coverages with their limits and deductibles, underwriting answers with their
question versions, the complete rating snapshot (rows, adjustments, net, fees, tax, total), and
the audit moments.

6.3 The document is the persistence unit, and the import path is strict: parse with unknown
members rejected, check the schema version, check the catalog version, check the domain
invariants, re-rate and compare. The field rules, the invariants a schema cannot express and the
versioning table are `docs/policy-document.md`.

6.4 A change to the format is a `schemaVersion` change with the versioning table of
`docs/policy-document.md` §7. A document is never silently reinterpreted.

6.5 A policy of the registry has a document of its own, the **policy file**: `schemaVersion: "2.0"`,
the registry record, the versions and the journal in one file (`docs/phase2-domain.md` §11, §10.5). It
is the unit the registry store keeps and the shape a backend would exchange, and it carries the phase-1
blocks of each version unchanged — parties, objects, coverages, underwriting and the premium of the
whole term — so a reader who knows a policy document already knows a version.

6.6 The phase-2 file is a **major** version of the format, and the two are not confused: a 1.x document
is a quote or a policy of phase 1 and is read by the phase-1 import; a 2.x file is a registry policy and
is read by the strictly replaying reader of §10.5. The status enum gained `CANCELLED`, which is why the
version changed at all.

---

## §7 Conventions and toolchain

7.1 `net11.0`, named once in `Directory.Build.props`. The code must not use an API that exists
only in .NET 11, so that pinning the framework to `net10.0` — when the toolchain of a machine
or a runner does not carry .NET 11 — stays a one-line change with no code edits.

7.2 Nullable reference types enabled, warnings are errors, analyzers at
`latest-recommended`, code style enforced in the build. A warning is fixed, never suppressed.

7.3 Central package management: versions in `Directory.Packages.props`, nothing versioned in a
project file.

7.4 Approved packages, by project, and nothing else without a decision recorded here:
MSTest v4 and bUnit and NetArchTest (tests), MudBlazor (UI only). `System.Text.Json` is
in-box. JSON Schema validation is a tool of the repository (`tools/`), not a package of the
application.

7.5 `dotnet build` is warning-free, `dotnet test` is green offline, and the WebAssembly publish
is reproducible from the repository alone.

7.6 GitHub Actions is the integration: setup the SDK, restore, build, test, run the document
check of §8.3, publish the WebAssembly app, deploy to GitHub Pages. A red pipeline blocks the
merge; there is no other gate.

7.7 The published payload is measured, not assumed: the workflow reports the size of the
published `wwwroot`. Trimming and Brotli compression are on. Ahead-of-time compilation is a
decision taken on that number, not before it.

7.8 Nothing arrives in `main` directly: branch and pull request. The repository is public, so
code, comments and documentation are in English, with no internal notes, no card numbers, no
names of documents that live outside the repository, and no secrets — there are none to keep.

7.9 No tracked file names the machine it was written on: no home directory, no checkout path,
no host name. Where a checkout lives is the decision of the machine.

7.10 Every fact a reader needs is in this repository: this file, `docs/`, and the tests. A
tracked file that points at a document nobody who clones can open is a dead address.

---

## §8 How the constitution is enforced

8.1 `tests/PilotPolicyAdmin.Architecture.Tests` holds the rules of §4 with NetArchTest and
MSTest. Layer names come from a single layer registry anchored on a type that must exist for
the layer to be the layer it claims to be — `Domain` on `Policy`, `Application` on
`ILineCatalog`, `Infrastructure.Mock` on the line catalog, `UI` on `Program` — so a rename
breaks the build instead of silently passing a rule aimed at a namespace that no longer exists.
NetArchTest expressivity is verified on a spike with a planted violation and a negative control
before the rules are written; a rule that cannot fail is not a rule.

8.2 What each rule is held by:

| Rule | Held by |
|---|---|
| §4.1–§4.6 project references and namespaces | architecture tests, one per rule |
| §4.4 the composition root is the only adapter-aware type | architecture test on the UI assembly, composition root filtered by name |
| §4.7 use cases are sealed, have ports, are stateless | architecture test for `sealed`, in both use-case namespaces; the rest by review (§8.4) |
| §4.8 no browser capability in a use case | architecture test (no dependency on `Microsoft.JSInterop`, `System.Net.Http`, `Microsoft.AspNetCore.Components` from `Application`) |
| §4.9 rating is pure | tests: same request twice, identical breakdown; the engine has no injectable clock or IO by construction |
| §4.10–§4.11 document determinism and serializer | `Application.Tests`: byte-identical export of the same draft; the source-generated context is the only serializer used |
| §4.12 the UI computes no premium | `UI.Tests` (bUnit): the premium shown equals the engine output passed in |
| §4.13 no literal UI string | review (§8.4); a search for Cyrillic and English sentences in `.razor` files is part of it |
| §4.14 errors shown by code | `UI.Tests`: an error result renders its mapped resource text |
| §4.15 the aggregate is the write unit | `Application.Tests`: a registry write takes a whole policy, and no port offers a write of a version alone |
| §4.16 the registry ports are asynchronous | review (§8.4): the signatures are `ValueTask<Result<T>>`; compilers cannot check intent, a diff can |
| §4.17 the domain derives every amount | `Domain.Tests`: the premium example of `docs/phase2-domain.md` §9.4 to the cent, and a stored file whose amount was edited is refused |
| §4.18 nothing is deleted | architecture test: no port of the registry declares a `Delete`, `Remove`, `Drop` or `Replace` |
| §4.19 a version is validated by replay | `Application.Tests`: an endorsement whose content the catalog does not publish is refused with the phase-1 code of the limit |
| §5.2–§5.5 catalog validity | domain tests: every line loads, and each invalid catalog is rejected |
| the policy rules, `docs/policy-rules.md` | `Domain.Tests`, one test per rule: a valid draft of every status has no finding, and a draft with one broken rule reports it |
| §6.1 the formula | `Domain.Tests` rating suite, exact expected values of `docs/rating-model-v1.md` §9 |
| §6.2–§6.4 the document | §8.3, plus `Application.Tests` round-trip and re-rate |
| §6.5–§6.6 the phase-2 file | `Application.Tests`: a policy file round-trips through its JSON byte-identically, and a file of another major version or with an edited amount is refused; `UI.Tests`: a stored policy is written as one file and one index entry and read back |
| the registry rules, `docs/phase2-domain.md` §10 | `Domain.Tests`: the aggregate writes one version and one transaction together, refuses an empty batch, an item that does not follow from the two versions, an action the change type does not allow, a named insured the contract did not name, a second cancellation and an endorsement of a cancelled policy; `PolicyAggregate.Rehydrate` refuses a broken chain, an orphan version and a tampered amount. `Application.Tests`: every change type of §7.1 re-rates the whole resulting version, writes the next version and its entry, and leaves the version it replaces untouched |

8.3 The document is checked by two things, because no rule about a file can be a NetArchTest
rule:

- `tools/validate-policy-schema.py` proves the schema is valid JSON Schema 2020-12, that
  `docs/policy.sample.json` validates against it, that its references resolve, that every
  premium row and the policy totals reproduce the formula of `docs/rating-model-v1.md`, and that
  twenty-six mutation cases and three reference cases behave as §6.2 promises. It runs in the
  workflow of §7.6.
- `Application.Tests` proves the builder produces a document that deserializes back under
  strict options (unknown members rejected), that the same draft exports byte-identically, and
  that re-rating the document reproduces its rows and total within 0.01.

8.4 Rules held by review, listed here so a green build is not read as covering them:

- the domain invariants of `docs/policy-document.md` §4 that need a policy in a state (dates,
  uniqueness, one insured party) — covered by domain tests, not by an architecture rule;
- §4.7 statelessness and §4.13 no literal strings;
- §4.16 the asynchrony of the registry ports: a signature is visible in a diff, and the interface is the
  contract a backend implements;
- §7.8–§7.10 (English, machine paths, dead references): no test reads the text of a tracked file, so the
  search a reviewer runs is the verdict.

---

## §9 Decisions, and why

| Decision | Reason |
|---|---|
| No MediatR, no CQRS dispatcher | The pilot has one subject and one client. A `sealed` use case with a port is the smallest thing that is testable; a dispatcher would add indirection without a second host to justify it. |
| No EF Core, no database project | There is no server. Persistence is the document in `localStorage`, and the document is the contract a backend would accept. |
| Single line per policy | A bundle needs a rule of shared parties, shared limits and joint premium that the pilot does not need to prove. |
| One premium row per selected coverage | A line prices liability, property and assistance differently — flat, per mille of a sum insured, a fraction of a trip cost. One line-level base rate cannot express that, and a per-coverage row is what the catalog already describes. |
| Limit and deductible loadings are multipliers of the rated base, not money deltas | The same limit must cost more for a risk that costs more; a flat surcharge would price a 500,000 limit identically for a young driver and a careful one (`docs/rating-model-v1.md` §1). |
| The minimum premium and the fees are adjustment lines | The total then adds up from what the document shows, and a premium above the sum of the rows is explainable instead of looking like a defect. |
| A factor prices only the coverages its `appliesTo` names | The driver's age must not price towing and rental, and the theft device must not price liability: irrelevant data must stay out of the arithmetic. |
| The draft store keeps documents, not entities | One format to validate, one format to hand to a backend, one format to diff — and no second serialization of the domain. |
| `Infrastructure.Mock` in the UI assembly's references | WebAssembly has no server to compose the graph, so the composition root is the client. It is confined to `Program.cs` and tested (§4.4). |
| MudBlazor | The product decision for the wizard and the theme; it is a UI package and stays inside `UI`. |

Phase 2 keeps the model of phase 1 and adds the registry to it. The decisions it takes, and why:

| Decision | Reason |
|---|---|
| Phase 2 adds no project | The registry is another use of the same four layers: a fifth project would move the ports, the aggregate or the adapter out of the layer that owns it, and the dependency rules of §4 would have to be rewritten to say nothing new. |
| The registry record is `IssuedPolicy`, in `Domain.Registry` | The phase-1 `Policy` is the draft and stays the draft. The record exists only after issue and is read as issued or cancelled, so the code names it for what it is instead of giving one class two lives. |
| The registry ports are asynchronous, the draft store is not | A port is the contract a real backend implements, and a browser cannot call a server in the same turn; the UI awaits either way. The draft store keeps documents in the browser's storage and is the only implementation it will have. |
| The journal is read-only as a port | One endorsement writes one version and one transaction. A port that appended an entry on its own could write a version without its transaction, and the promise of §10.1 would be unkeepable. |
| The version premium is computed by the factory, never passed in | An amount a caller passes is an amount a stored file can lie about. `PremiumPeriod` is the only source of a period amount, and reading a policy back re-derives it. |
| The resulting version is validated by replaying it as a draft | The rules of an issued policy exist in phase 1 and are tested there. A second copy in phase 2 would drift from the first, and the finding would lose the code the UI already translates. |
| An endorsement request carries the resulting content, not a list of edits to apply | A content is one state, and one state cannot be half-applied. The item list says what changed and the domain checks that the two agree, which is what makes a batch atomic. |
| A `LIMIT` or `DEDUCTIBLE` item names its coverage | A limit and a deductible have no identity of their own in phase 1. Several limit changes of one coverage may travel in one endorsement, and the catalog validates the resulting version anyway. |
| The plan code lives in a version | A travel policy is priced by its plan: a version that did not record it could not be re-rated, and the document of phase 2 must be reproducible against the catalog it names. |
| The refund basis is pro-rata | The working default of `docs/phase2-domain.md` §9.2 and §13.2. A short-rate cancellation is a different formula and changes one method of `PremiumPeriod` and its test. |

---

## §10 Phase 2: the registry, the versions and the journal

Phase 1 ends at issue. Phase 2 begins there: the issued policy becomes a record in a **registry**, every
amendment is an **endorsement** that writes a new immutable **version**, every event is an entry in an
append-only **journal**, and a policy is **cancelled** without ever being deleted.

`docs/phase2-domain.md` is normative for the model, the statuses, the rules and the file format. This
section is how the code holds it: the aggregate, the ports, the use cases and the checks that keep the
model true. The types and the use cases described here exist in the repository.

### 10.1 The aggregate is the write unit

The **policy aggregate** is the registry record with its versions and its journal. It is the unit of
consistency, and it is what crosses the port:

- an applied endorsement writes **one version and one transaction together**;
- a cancellation writes **one transaction and the status change**, and no version, because the content of
  the policy does not change;
- the registry row is a **projection** of the aggregate, never a second truth.

`PolicyAggregate` is a `sealed record`. `Register` builds version 1 and the new-business entry; `Endorse`
and `Cancel` return the next state or the first finding; `Rehydrate` rebuilds a stored policy and refuses
one that does not replay. There is no way to append a version without its entry, because there is no method
that does. The journal is in processing order: `Cancel` refuses an entry dated before the one it would
follow, and `Rehydrate` refuses a stored journal whose dates go backwards (`transaction.date_invalid`,
`docs/phase2-domain.md` §8.2).

### 10.2 The ports

| Port | Layer | Answers |
|---|---|---|
| `IPolicyRepository` | `Application/Abstractions` | `ListAsync`, `SummarizeAsync`, `OpenAsync`, `AddAsync`, `SaveAsync`, `ContainsPolicyNumberAsync` |
| `ITransactionRepository` | `Application/Abstractions` | `ReadJournalAsync`, `SearchAsync` — read-only by design (§4.15) |

`AddAsync` writes a policy the registry does not hold: issue, version 1 and new business. `SaveAsync`
writes the next state of a policy it holds, on the condition that the given aggregate **extends** the
stored one — a version or an entry the store holds is never dropped. The store owns three rules and nothing
else: a policy number is unique, history is never removed, and the write is atomic. Everything else is the
domain's.

The members are `ValueTask<Result<T>>` (§4.16). The mock adapter answers a completed task because
`localStorage` is synchronous; a backend adapter awaits a server with the same signatures, and neither the
use cases nor the components change.

### 10.3 The use cases

| Use case | Takes | Answers | Refuses with |
|---|---|---|---|
| `RegisterIssuedPolicy` | the issued draft, a description, an author | the registry record | `policy.not_issued`, `registry.catalog_unknown`, a phase-1 finding, `policy.number_duplicate` |
| `OpenPolicy` | a `policyId` | `OpenedPolicy`: the aggregate, the reading of the day, the premium figures | `policy.not_found` |
| `ApplyEndorsement` | a `policyId` and an `EndorsementRequest` | the policy after the change | `policy.not_found`, `policy.not_issued`, `endorsement.*`, `driver.last_removed`, `object.last_removed`, a phase-1 finding |
| `PreviewEndorsement` | a `policyId` and an `EndorsementRequest` | `EndorsementPreview`: the next version, its effective date, its premium and the change it would record | the findings of `ApplyEndorsement` |
| `CancelPolicy` | a `policyId`, a reason and its text, a description, an author | the cancelled policy | `policy.not_found`, `policy.status_invalid`, `cancellation.*`, `policy.not_in_force` |
| `ReadOverview` | a `PolicyRegistryQuery` | `RegistryOverview`: page, aggregates, last entries | the failure of the store |

Every use case is a `sealed` class with one `ExecuteAsync`, its ports in the constructor and no state
between calls (§4.7). The **day of the readings comes from `IClock`**, never from the component: a page
shows the numbers a test pins with a fixed clock, and the UI cannot ask for a different day than the one
the registry was read on.

`ApplyEndorsement` does four things, in this order: it opens the aggregate; it replays the requested
content as the issued draft it describes (`PolicyContent.ToDraft`) and validates it with the phase-1 rules;
it prices the whole resulting version through `IRatingService` at the pinned catalog version; and it lets
the aggregate write the version and the entry. A finding stops the whole batch — there is no draft
endorsement to come back to.

`PreviewEndorsement` is that evaluation without its ending: it stops before the store and answers the state
the change would produce, so the amount a wizard shows while a reader edits is the amount the journal records
after they confirm. The two use cases share one evaluator (`EndorsementEvaluator`), which is why a preview
cannot price a change the apply would refuse — a second pricing path would be a second answer.

`RegisterIssuedPolicy` is the bridge between the phases and the only way a policy enters the registry: the
draft is issued by `IssuePolicy`, the content is priced one last time so the stored premium is the engine's
output of the moment, and the number is checked against the registry, because uniqueness is a fact of the
registry and not of one policy.

`CancelPolicy` ends the cover and changes nothing else: the aggregate sets the status to `CANCELLED`, records
the cancellation block, and appends one `CANCELLATION` entry that carries the refund and is the last entry of
the journal. The record stays in the registry with its versions and its journal, and reads as cancelled from
the day it was processed — the effective date says when cover ends, not when the record changed. It refuses a
second cancellation (`cancellation.already_cancelled`), a term that has ended (`policy.not_in_force`) and an
`OTHER` reason without its text (`cancellation.reason_invalid`); a refusal writes nothing. A cancellation
processed before the cover starts takes effect at inception and refunds the whole premium — a flat
cancellation, and the same formula as any other refund. A `CANCELLED` policy is terminal: an endorsement of it
is refused (`policy.not_issued`), and the status filter of the list, the aggregates and the journal all keep
answering for it, because nothing is deleted.

### 10.4 The domain types

| Type | Is | Holds |
|---|---|---|
| `IssuedPolicy` | the registry record | identity, line, catalog version, currency, jurisdiction, form, term, status, current version number, cancellation |
| `PolicyVersion` | one immutable state | number, effective date, term days, period days, content, full-term snapshot, period premium |
| `PolicyContent` | the parts of a version | plan, parties, objects, coverages, underwriting answers |
| `Endorsement` + `EndorsementItem` | the change set | what kind, what happened, which target, a sentence |
| `PolicyTransaction` | one journal entry | sequence, type, both dates, signed change, description, the detail of its kind |
| `PolicyCancellation` | the end of cover | when processed, when it takes effect, why |
| `PolicyTerm` | the days of cover | effective and expiration; the denominator of every ratio |
| `PremiumPeriod` | the arithmetic of §9 | version premium, unearned premium, endorsement change, cancellation refund |
| `PolicyReading` | a reading, not a status | not yet effective, in force, term ended, cancelled |

Four rules of the model are structural, and that is deliberate:

1. **A version premium cannot be entered.** `PolicyVersion.Write` computes the term days, the period days
   and the amount from the snapshot, and `Rehydrate` recomputes all three and refuses a file that disagrees
   (`version.premium_mismatch`). The arithmetic is `PremiumPeriod`, the same class the journal uses, and
   `docs/phase2-domain.md` §9.4 is a test to the cent.
2. **An amount is rounded once, when it is stored.** A change is the difference of two rounded version
   premiums, not the rounded difference of two rates: the journal adds up for a reader, and the cent that a
   pure rate delta would move is the price of that property.
3. **A version has no status.** A version is not yet effective, in force or superseded — readings of its
   effective date and of the next version, never stored states. `PolicyStatus` gained `Cancelled`, and only
   the record has it.
4. **A date is never back-dated.** An endorsement takes effect on the day it is applied: the aggregate
   reads the day from the moment the use case passes, refuses one outside the term or before the current
   version, and the version chain stays linear. A cancellation processed before the cover starts takes
   effect at inception and refunds the whole premium — a flat cancellation, and the same formula.

### 10.5 The phase-2 policy file

A registry policy is stored and exchanged as a **policy file** (`schemaVersion: "2.0"`,
`docs/phase2-domain.md` §11): the registry record, the versions and the journal. A version carries the
phase-1 blocks unchanged — parties, objects, coverages, underwriting and the premium of the whole term —
and adds the period amount beside them. There is no per-row proration in the file: a second rounding point
would break the sum.

- `PolicyFileDocumentBuilder` writes the file from the aggregate, deterministically: the same policy and
  the same catalog version produce a byte-identical file.
- `PolicyFileDocumentReader` reads it strictly: the shape is refused by the codec (unknown members
  rejected), the major version by the reader, and then the file is **replayed** — the chain in order, the
  journal in order, every version's days and period amount re-derived, every change and refund recomputed
  from the two versions it joins, a version without its entry refused, an entry after a cancellation
  refused.
- The reader does **not** re-rate. Re-pricing a stored policy needs the catalog of the day it was issued,
  which is a question for the import of a draft and not for the store of the registry. What is checked is
  arithmetic, and that is what makes a stored policy a record rather than a picture.
- How the store lays the file out is the adapter's business. The mock keeps an index of the policies it
  holds and one file per policy under its own keys; a backend keeps rows. Both write the file and both read
  it through the same two classes. On an empty registry the mock also installs the seeded book of
  `docs/phase2-domain.md` §5 — several policies across the three lines, one amended and one cancelled — and
  it installs it the way every other policy is written: replayed as an issued draft, priced, registered,
  endorsed and cancelled through the use cases, so the book cannot drift from the model.

### 10.6 What a real backend must implement, and what it must not

A backend replaces `AddMockInfrastructure` with a client of its own and implements the two ports. It owes
the application exactly three properties, and no more:

1. **Uniqueness of the policy number** — `policy.number_duplicate` when a number is taken.
2. **No deletion of history** — a write that would drop a version or an entry is refused
   (`version.immutable`, `transaction.immutable`).
3. **Atomicity of one write** — a version and its entry land together or not at all.

It must not re-validate the policy, re-price a version, re-number anything or invent a status: those are
the domain's, and a second opinion in the store is the defect that phase 1 spent its tests preventing.

### 10.7 What is deliberately not here

- **No deletion, anywhere.** There is no delete in the ports, in the store or in the UI. A cancelled policy
  stays in the registry, read-only, and a correction is a new endorsement.
- **No renewal, reinstatement or rewrite.** A term that ends does not change the status; a new term is a
  new policy.
- **No expiry job.** `Not yet effective`, `In force` and `Term ended` are readings of a day, computed when
  the registry is read; nothing runs in the background to notice that a term ended.
- **No endorsement fee.** A fee is catalog data; adding one is a catalog change, not a domain change.
- **No 2.0 JSON Schema yet.** The file is described by `docs/phase2-domain.md` §11, and the schema of
  phase 1 covers the blocks a version reuses. A schema for the phase-2 file is a tool of the repository
  (§8.3), not a package, and it is owed before the format leaves the pilot.
- **Two codes the domain document's table does not carry yet.** `endorsement.reason_invalid` refuses an
  endorsement for `OTHER` without a text (the document requires the text in §3.3) and `registry.catalog_unknown`
  refuses a policy whose catalog version the application does not carry, as the phase-1 import does. Both
  are stable codes the UI translates; both belong in `docs/phase2-domain.md` §10 at its next revision.

