# Pilot Policy Admin — Architecture

The constitution of this repository. Every rule below that a test can hold is held by
`tests/PilotPolicyAdmin.Architecture.Tests`: **a rule not covered by a test is not a rule.**
The rules that no test can carry are named in §8.4 instead of being quietly left out.
Changing a rule means changing this file and the test in the same pull request — never
silencing the test.

> **Status: target.** This file is written before the solution exists. The first implementation
> creates exactly the projects of §2 and nothing else; §8.2 says which rules are green from
> the first build and which arrive with the code they describe.

---

## §1 What this application is

A **policy administration application for one insurance line at a time**: a person is quoted,
the risk is described, coverages, limits and deductibles are chosen, underwriting questions
are answered, the premium is rated, and the policy is bound and issued — ending in a canonical
JSON document of the policy.

**Owns:** the policy draft and its lifecycle (`quote → bound → issued`), the line catalog
(coverages, factors, questions, tariff tables), rating, validation of the policy against its
line, the policy document, its UI, its translations.

**Does not own:** identity and login, payment, billing, claims, endorsements, renewals,
cancellations, PDF or any other printable output, and any server. There is no backend in this
repository and no database.

1. It is a **client-only** application: Blazor WebAssembly, published as static files to
   GitHub Pages. Nothing may require a server at runtime — no API call, no server-side
   rendering, no database.
2. **Every port has a mock implementation now and a real one later.** `Infrastructure.Mock`
   is a set of adapters, not a test double scattered through the UI: replacing it with a
   backend client must change neither `Application` nor `UI` (§4.3).
3. **Lines are data.** The core knows the shape of a line, not the lines themselves. Adding a
   line is a configuration and translations, not an edit of the engine or the wizard (§5).
4. **The premium is derived, never stored.** The draft holds selections; the number shown and
   the number exported are the same engine output, computed at that moment (§4.9).
5. **One policy, one line, one currency, one document.** Bundles, mid-term changes and
   currency conversion are out of scope by decision, not by omission (§9).

---

## §2 Layers and projects

Dependencies point inward. Nothing points sideways into an adapter and nothing points at the
host.

```text
                PilotPolicyAdmin.UI            (Blazor WebAssembly; composition root in Program.cs)
                 │              │
                 │              └──────────►   PilotPolicyAdmin.Infrastructure.Mock
                 ▼                                  │  (line catalog, draft store, clock, numbers)
        PilotPolicyAdmin.Application  ◄─────────────┘
                 │
                 ▼
        PilotPolicyAdmin.Domain
```

| Project | Owns |
|---|---|
| `PilotPolicyAdmin.Domain` | Entities, value objects, the line contract, the rating engine, the policy rules. No framework, no serialization attributes, no IO. |
| `PilotPolicyAdmin.Application` | Use cases, the ports they need, the policy document (wire model, builder, serializer context). No Blazor, no JS, no infrastructure. |
| `PilotPolicyAdmin.Infrastructure.Mock` | Implementations of the ports: line catalog, draft store (localStorage), clock, policy numbers. No business rules. |
| `PilotPolicyAdmin.UI` | Blazor pages and components, the wizard, the side-panel premium, translations, theme and layout. `Program.cs` is the only composition root. |
| `tests/PilotPolicyAdmin.Domain.Tests` | Policy rules and rating engine, exact expected values. |
| `tests/PilotPolicyAdmin.Application.Tests` | Use cases and document building against in-test fakes. |
| `tests/PilotPolicyAdmin.Architecture.Tests` | §4. One test per rule, citing it. |
| `tests/PilotPolicyAdmin.UI.Tests` | bUnit: the critical path through the wizard, JSON view, language switch. |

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
src/PilotPolicyAdmin.Application/
    Abstractions/ ports (ILineCatalog, IPolicyDraftStore, IRatingService, IPolicyDocumentBuilder,
                  IPolicyDocumentCodec, IPolicyNumberGenerator, IClock)
    Policies/     use cases of the draft lifecycle
    Documents/    PolicyDocument + nested records, PolicyDocumentBuilder, PolicyDocumentJsonContext
    DependencyInjection.cs
src/PilotPolicyAdmin.Infrastructure.Mock/
    LineCatalog/  the three lines, as typed configuration
    DraftStore/   localStorage adapter (JS interop), serialized documents only
    Runtime/      SystemClock, PolicyNumberGenerator
    DependencyInjection.cs
src/PilotPolicyAdmin.UI/
    Pages/        Home, Wizard, Policy (JSON view)
    Components/   step components, coverage cards, premium panel, language switch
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

4.7 A use case is a `sealed` class in `Application/Policies` with one public method and its
ports injected through the constructor. It returns `Result<T>` with a stable error code and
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
| §4.7 use cases are sealed, have ports, are stateless | architecture test for `sealed`; the rest by review (§8.4) |
| §4.8 no browser capability in a use case | architecture test (no dependency on `Microsoft.JSInterop`, `System.Net.Http`, `Microsoft.AspNetCore.Components` from `Application`) |
| §4.9 rating is pure | tests: same request twice, identical breakdown; the engine has no injectable clock or IO by construction |
| §4.10–§4.11 document determinism and serializer | `Application.Tests`: byte-identical export of the same draft; the source-generated context is the only serializer used |
| §4.12 the UI computes no premium | `UI.Tests` (bUnit): the premium shown equals the engine output passed in |
| §4.13 no literal UI string | review (§8.4); a search for Cyrillic and English sentences in `.razor` files is part of it |
| §4.14 errors shown by code | `UI.Tests`: an error result renders its mapped resource text |
| §5.2–§5.5 catalog validity | domain tests: every line loads, and each invalid catalog is rejected |
| the policy rules, `docs/policy-rules.md` | `Domain.Tests`, one test per rule: a valid draft of every status has no finding, and a draft with one broken rule reports it |
| §6.1 the formula | `Domain.Tests` rating suite, exact expected values of `docs/rating-model-v1.md` §9 |
| §6.2–§6.4 the document | §8.3, plus `Application.Tests` round-trip and re-rate |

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
- §7.8–§7.10 (English, machine paths, dead references): no test reads the text of a tracked
  file, so the search a reviewer runs is the verdict.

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
