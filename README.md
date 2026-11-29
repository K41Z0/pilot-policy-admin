# Pilot Policy Admin

A policy administration application for one insurance line at a time: quote a risk, describe it,
choose coverages, limits and deductibles, answer the underwriting questions, rate the premium, bind
and issue the policy — ending in a canonical JSON document of the policy. From the issue onward the
policy is administered: a registry of issued policies, immutable versions written by endorsements,
cancellation that keeps the record, and a journal of every transaction.

The application is client-only: a Blazor WebAssembly app published as static files to GitHub Pages.
There is no server and no database.

`ARCHITECTURE.md` is the constitution of this repository: the layers, the dependency rules, the
catalog of lines and how each rule is enforced. The rating formula is `docs/rating-model-v1.md`, the
policy document is `docs/policy-document.md` with `docs/policy-schema-v1.json` and a validated
example in `docs/policy.sample.json`, the rules a draft must satisfy are `docs/policy-rules.md`, and
the registry, its versions, endorsements, cancellation and the journal are `docs/phase2-domain.md`.

## Build and test

```bash
dotnet restore
dotnet build
dotnet test
```

The .NET SDK version is pinned in `global.json`, the target framework once in
`Directory.Build.props`, and every package version in `Directory.Packages.props`.

The solution targets .NET 10 LTS. The intended baseline is .NET 11; the toolchain on the machine and
on the runner carries .NET 10, and moving to .NET 11 is one line in `Directory.Build.props` plus the
package band in `Directory.Packages.props` — no source change, because no API used here exists only
in .NET 11.

## The policy document check

The JSON Schema, the sample document and the premium arithmetic of the sample are checked by a
script that runs in the pipeline:

```bash
python3 -m venv .venv-tools
.venv-tools/bin/pip install jsonschema
.venv-tools/bin/python tools/validate-policy-schema.py
```

## Run the application locally

```bash
dotnet run --project src/PilotPolicyAdmin.UI
```

## Publish the static site

```bash
dotnet publish src/PilotPolicyAdmin.UI --configuration Release --output artifacts/publish
```

The site is `artifacts/publish/wwwroot`. The pipeline publishes it, reports the size of the payload
and deploys it to GitHub Pages on every push to `main`:
<https://k41z0.github.io/pilot-policy-admin/>.

## Layout

```text
src/PilotPolicyAdmin.Domain              entities, value objects, the line contract, rating, policy rules
src/PilotPolicyAdmin.Application         use cases, the ports they need, the policy document
src/PilotPolicyAdmin.Infrastructure.Mock mock adapters: line catalog, draft store, clock, numbers
src/PilotPolicyAdmin.UI                  Blazor pages and components, translations, composition root
tests/PilotPolicyAdmin.Domain.Tests      policy rules and rating engine
tests/PilotPolicyAdmin.Application.Tests use cases and document building against in-test fakes
tests/PilotPolicyAdmin.Architecture.Tests the dependency rules of ARCHITECTURE.md §4
tests/PilotPolicyAdmin.UI.Tests          bUnit: the critical path through the wizard
```
