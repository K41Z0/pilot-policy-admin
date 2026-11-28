# Rating model v1

How a premium is computed. Normative for the application: the domain engine implements this
document, `tests/PilotPolicyAdmin.Domain.Tests` proves it, and the `premium` block of the policy
document (`docs/policy-document.md`) is exactly its output.

The model is **configuration, not code**: every rate, factor band, limit and deductible in it
comes from the line catalog. Adding a line, or changing a tariff, changes catalog data and
bumps the catalog version — never the engine.

---

## §1 The formula

One premium per selected coverage, summed, then adjusted for the line minimum, fees and tax:

```text
base       = rate applied to exposure          (FLAT | PER_MILLE | PERCENT_OF_EXPOSURE)
rated      = base × f1 × f2 × … × fn           factors that apply to this coverage
premium    = round(rated × limitMultiplier × deductibleMultiplier)
net        = Σ premium + minimum-premium adjustment
fees       = Σ fee adjustments
tax        = round((net + fees) × taxRate)
total      = net + fees + tax
```

`round(x)` is `Math.Round(x, 2, MidpointRounding.AwayFromZero)`. It is applied to each premium
row, to the tax, and never in the middle of a multiplication.

**How this is the product formula.** The product decision states the premium as *base tariff ×
line factors + correction for limits and deductible*. A limit option and a deductible option
are published as multipliers of the coverage base, so the same option prices correctly for a
different risk — a 500,000 limit costs more for a young driver than for a careful one. Written
out, the correction is exactly the loading of the rated base:

```text
premium = rated + rated × (limitMultiplier × deductibleMultiplier − 1)
          └── base × factors ──┘   └──────────── correction ────────────┘
```

The document therefore reports the correction as money (`premium − rated` per row) while the
catalog keeps publishing multipliers. A flat money surcharge would break that property: the
surcharge would be the same for a risk that costs 300 and one that costs 3,000.

**Why the row is rounded before the policy total.** The published document must add up for a
reader: the sum of the rows is the net premium, and the net plus fees plus tax is the total.
Rounding a row to cents and adding cents is exact; carrying more decimals into the total would
make the document show figures that do not sum.

---

## §2 Terms

| Term | Meaning | Where it lives |
|---|---|---|
| **Rate** (`rate`) | Published price of one unit of exposure, or a fraction of an exposure amount: `FLAT` (money), `PER_MILLE` (per 1,000 of an amount), `PERCENT_OF_EXPOSURE` (fraction of an amount). | Catalog, per coverage. |
| **Exposure basis** (`basis`) | What one unit is: `PER_VEHICLE_YEAR`, `PER_LOCATION_YEAR`, `PER_PERSON_TRIP`, `PER_TRIP`, `FLAT_POLICY`. | Catalog, per coverage. |
| **Units** | How many units this policy carries: the number of vehicles or locations, the number of insured travellers, the number of days, or 1. | Derived by the engine from the policy. |
| **Factor** | Situation of the risk (territory, driver age, roof age, destination zone) with one multiplier per band. | Catalog, `factors[].bands[]`. |
| **`appliesTo`** | The coverages a factor prices. `*` means every coverage of the line. | Catalog, per factor. |
| **Limit set** | A named combination of limits (including split limits) with its multiplier. | Catalog, `coverages[].limitSets[]`. |
| **Deductible option** | Deductible amount (or percent, or waiting days) with its multiplier; a higher deductible multiplies the premium below 1. | Catalog, `coverages[].deductibles[]`. |
| **Minimum premium** | Floor of the line. Applied as its own adjustment line, never by editing a row. | Line configuration. |
| **Fee** | A charge on the policy (issue fee), its own adjustment line. | Line configuration. |
| **Tax rate** | Rate applied to net plus fees. 0 in the pilot, until a jurisdiction is confirmed. | Line configuration. |

Money is `decimal`, never `double`; multipliers are `decimal` with four decimal places.
The currency is the policy's; the engine converts nothing.

---

## §3 The algorithm

`Rate(line, request) -> Result<PremiumSnapshot>` — a pure function: no clock, no IO, no
randomness, no dependency on the draft. Same catalog version and same request give the same
snapshot.

```text
 1. resolve the line by lobCode and catalogVersion            -> else rating.catalog_unknown
 2. for each coverage selected in the request:
 3.    units = exposure units of the coverage basis            -> else rating.exposure_unknown
 4.    base  = rate applied to units and, for PER_MILLE and
             PERCENT_OF_EXPOSURE, to the amount the basis names
                                                              -> else rating.exposure_unknown
 5.    for each factor of the line whose appliesTo covers this coverage,
       in catalog order:
         a value for the factor's source is present            -> else rating.factor_missing
         the value falls in exactly one band                   -> else rating.factor_band_unknown
         multiplier > 0                                        -> else rating.config_invalid
       rated = base × product of the multipliers                 (no rounding in between)
 6.    limits: the requested limitSet exists for the coverage  -> else rating.limit_unknown
       deductible: the requested option exists                  -> else rating.deductible_unknown
 7.    premium = round(rated × limitMultiplier × deductibleMultiplier)
 8. adjustments: if Σ premium < minimumPremium, add a MINIMUM adjustment of the difference,
    then one FEE adjustment per fee of the line
 9. net = Σ premium + MINIMUM adjustments
10. tax = round((net + Σ fees) × taxRate);   total = net + Σ fees + tax
11. return the snapshot: rows in catalog order, adjustments, net, fees, taxRate, tax, total,
    minimumPremiumApplied
```

Rules the tests hold:

- **Catalog order is the order.** Rows follow the catalog's coverage order; each row lists its
  applied factors in the catalog's factor order. Two runs on the same input produce
  byte-identical output, so two exports are diffable.
- **No intermediate rounding.** The product of the factors is not rounded, the loadings are not
  rounded; only the row premium, and the tax, are.
- **A factor is not optional once it applies.** If the line declares a factor that prices this
  coverage and the request has no value for it, that is an error, not a default. A silent
  default is how a quote is sold at the wrong price.
- **A factor is not applied where it does not belong.** The driver's age does not price
  towing and rental; the theft device does not price liability. This is `appliesTo`, and it is
  what keeps irrelevant data out of the arithmetic.
- **The correction is derived, never entered.** `premium − rated` is the correction; nothing in
  the request can set it.
- **The minimum premium is an adjustment line.** It is visible in the document and in the
  breakdown, so a total above the sum of the rows is explainable instead of looking like a bug.
- **The engine does not judge the policy.** It refuses a selection it cannot price (§3, steps
  1–6) and says nothing about coverages forbidden together, dates, parties or status. Those are
  the policy's rules, declared by the catalog and enforced before the engine runs.

---

## §4 The contract the catalog must satisfy

The engine reads the catalog the application ships (see `ARCHITECTURE.md` §5 for where it
lives). That catalog is the data; this section is the contract between the data and the engine.

```csharp
public sealed record Rate(string Type, decimal Value, string? ExposureField);
public sealed record LimitEntry(LimitScope Scope, decimal Amount, DerivedFrom? DerivedFrom);
public sealed record LimitSet(string Key, string Label, IReadOnlyList<LimitEntry> Limits, decimal Multiplier);
public sealed record DeductibleOption(string? Group, DeductibleType Type, decimal Amount,
                                      DeductibleBasis Basis, decimal Multiplier);
public sealed record CoverageDefinition(
    string Code, string Label, CoverageCategory Category, AppliesTo AppliesTo,
    ExposureBasis Basis, Rate Rate, IReadOnlyList<LimitSet> LimitSets,
    IReadOnlyList<DeductibleOption> Deductibles, bool Mandatory);
public sealed record FactorBand(string Key, string Label, decimal? Min, decimal? Max, decimal Multiplier);
public sealed record FactorDefinition(string Code, string Label, FactorKind Kind, string Source,
                                      IReadOnlyList<string> AppliesTo, IReadOnlyList<FactorBand> Bands);
public sealed record LineDefinition(
    string Code, int CatalogVersion, string Currency,
    IReadOnlyList<CoverageDefinition> Coverages, IReadOnlyList<FactorDefinition> Factors,
    IReadOnlyList<QuestionDefinition> Questions,
    decimal MinimumPremium, IReadOnlyList<FeeDefinition> Fees, decimal TaxRate);
```

The contract adds to the catalog what the catalog of a draft does not yet carry. Each item is
required for the engine to be implementable and testable:

| Addition | Why |
|---|---|
| **Band semantics are half-open `[min, max)`** | A catalog can mix conventions — vehicle age written 4–7 next to driver age 21–25. One rule, applied by the loader, and every numeric source lands in exactly one band. |
| **Band coverage is validated at load** | Bands must not overlap and must cover the source's whole range; a gap is `rating.config_invalid` at startup, never a quote that fails at the counter. |
| **`derivedFrom {coverageCode, percent}` on a limit** | Homeowners B, C and D are percentages of A. The rule is catalog data, not code; the document records the resolved amount plus the derivation. |
| **`version` on every question** | An answer records `questionVersion`; without a version on the question, "the answer is stale" cannot be decided. |
| **Structured question effects** | `FACTOR(code)`, `REFER(reason)`, `DECLINE(reason)`, `REQUIRE(coverageCode)` as data. A sentence in a text field cannot be enforced. |
| **`minimumPremium`, `fees[]`, `taxRate` per line** | A catalog may carry none of the three; the policy total needs all three. |
| **`appliesTo` on every factor, `*` allowed** | Already in the catalog; the engine treats `*` as "every coverage of the line" and never as "no coverage". |

---

## §5 The snapshot

```csharp
public sealed record AppliedFactor(string Code, string BandKey, decimal Multiplier);

public sealed record PremiumRow(
    string CoverageCode, Guid? ObjectId, RateType RateType, decimal RateValue, decimal ExposureUnits,
    decimal Base, IReadOnlyList<AppliedFactor> FactorsApplied,
    decimal LimitMultiplier, decimal DeductibleMultiplier, decimal Premium);

public sealed record Adjustment(string Code, string Label, AdjustmentKind Kind, decimal Amount);

public sealed record PremiumSnapshot(
    Guid SnapshotId, string EngineVersion, IReadOnlyList<PremiumRow> Rows,
    IReadOnlyList<Adjustment> Adjustments, decimal Net, decimal Fees, decimal TaxRate, decimal Tax,
    decimal Total, bool MinimumPremiumApplied);
```

The snapshot is created at bind and is immutable. It is what the side panel of the wizard shows,
what the JSON document serialises, and what a re-rate is compared against: `total` differs by
more than 0.01 → the policy cannot be issued. There is no second place where a premium is
computed for display.

`Rows` carry the rate and the exposure units so the document is auditable on its own: a reader
can recompute `base` from `rateType`, `rateValue` and `exposureUnits`, and `premium` from
`base`, the factors and the two multipliers, without the catalog.

---

## §6 Worked examples

Both are computed from the catalog by the contract of this document, with fees of 10.00 and a
minimum premium of 50.00 (pilot placeholders), tax 0.

### Auto: one vehicle, cost new 28,000, garaged in Riga, driver 34 with 12 years of licence,
### 15,000 km/year and a 20 km commute, full safety devices, theft device, continuous prior
### insurance; BI 300/600, PD 100,000, MedPay 10,000, comprehensive and collision with a 300
### deductible, towing 250, rental 25/day.

| Coverage | Base | Factors applied (only those ≠ 1 are named) | Product | Limit | Deductible | Premium |
|---|---|---|---|---|---|---|
| `AUTO_LIAB_BI` | 120.00 | 9 — territory 1.10, commute 1.05, prior 0.95 | 1.0973 | 1.1500 | 1.0000 | 151.42 |
| `AUTO_LIAB_PD` | 60.00 | 9 — as BI | 1.0973 | 1.0000 | 1.0000 | 65.84 |
| `AUTO_MEDPAY` | 25.00 | 10 — as BI, plus safety 0.95 | 1.0424 | 1.0000 | 1.0000 | 26.06 |
| `AUTO_COMP` | 90.00 | 13 — as BI, plus vehicle group 1.10, safety 0.95, theft 0.97 | 1.1122 | 1.0000 | 0.9000 | 90.09 |
| `AUTO_COLL` | 180.00 | 12 — as COMP without the theft device | 1.1466 | 1.0000 | 0.9000 | 185.75 |
| `AUTO_TOWING` | 12.00 | 2 — prior insurance 0.95 | 0.9500 | 1.0000 | 1.0000 | 11.40 |
| `AUTO_RENTAL` | 20.00 | 2 — prior insurance 0.95 | 0.9500 | 1.0000 | 1.0000 | 19.00 |
| Σ rows | | | | | | **549.56** |
| fee `POLICY_FEE` | | | | | | +10.00 |
| **total** | | | | | | **559.56** |

Two things to read from the table. The products differ per coverage because `appliesTo`
differs: towing is not priced by the driver's age, comprehensive is; the theft device prices
comprehensive and nothing else. And the same 0.90 deductible multiplier is worth 10.01 on
comprehensive (100.10 → 90.09) and 20.64 on collision (206.39 → 185.75), because it is a
percentage of a larger row — which is exactly why a flat surcharge would be wrong.

### Travel: one traveller, 41, Spain, 10 days, STANDARD plan, trip cost 2,600; medical 100,000,
### liability 100,000, AD&D 50,000.

| Coverage | Base | Product | Premium |
|---|---|---|---|
| `TRV_MED` | 18.00 | 1.0625 | 19.13 |
| `TRV_LIAB` | 4.00 | 1.0625 | 4.25 |
| `TRV_AD_D` | 5.00 | 1.0625 | 5.31 |
| Σ rows | | | 28.69 |
| `MIN_PREMIUM` adjustment | | | +21.31 |
| fee `POLICY_FEE` | | | +10.00 |
| **total** | | | **60.00** |

The product 1.0625 is the destination zone (EU, 0.85) times the duration band (8–14 days, 1.25).
The row sum of 28.69 is below the line minimum of 50.00, so the minimum is applied as its own
line: `net` is 50.00, `minimumPremiumApplied` is true, and the document shows 21.31 of
adjustment rather than an unexplained total.

---

## §7 What the model does not do, by decision

| Not in v1 | Why | Where it would go |
|---|---|---|
| Flat money surcharge for a limit or a deductible | The loading must scale with the risk (§1). | A second `loadingMode` in the catalog, and rating model v2. |
| Per-coverage rounding of the factors | One premium per coverage row; a second rounding point would not sum to the total. | — |
| Mid-term changes, pro-rata, cancellation, renewal | The pilot issues a policy and stops. | Documents of their own; the rating model gains a period input. |
| Multi-currency, exchange rates | One currency per policy; a static site has no rate feed. | A conversion port, not a change of the formula. |
| Discounts as their own concept | A multiplier below 1 is the discount; a second mechanism would duplicate it. | — |
| Taxes other than a single rate | Jurisdiction is a pilot assumption; the rate is 0 until the owner confirms one. | A jurisdiction table, keyed by `jurisdictionCode`. |
| Premium finance, instalments | Out of scope with billing. | — |

---

## §8 Errors

Stable codes; the UI translates a code, it never parses a message.

| Code | When |
|---|---|
| `rating.catalog_unknown` | No line with this `lobCode` and `catalogVersion` is registered. |
| `rating.coverage_unknown` | A selected coverage is not in the catalog version. |
| `rating.coverage_required_missing` | A coverage the catalog marks mandatory is not selected. |
| `rating.exposure_unknown` | The basis names an amount the policy does not carry (sum insured, trip cost), or units are zero. |
| `rating.factor_missing` | The request has no value for a factor that prices a selected coverage. |
| `rating.factor_band_unknown` | The value falls in no band, or in more than one. |
| `rating.limit_unknown` | The limit set is not offered by the coverage, or a limit entry is missing. |
| `rating.deductible_unknown` | The deductible option is not offered by the coverage, or a grouped deductible is chosen twice with different amounts. |
| `rating.config_invalid` | The catalog itself is broken: a multiplier ≤ 0, a band gap or overlap, a derived limit whose base is not selected, an amount with more than two decimals, a missing label. Checked when the line loads. |

---

## §9 What the tests must prove

`tests/PilotPolicyAdmin.Domain.Tests`, rating suite. The §6 figures are exact expected values.

| Test | Input | Expected |
|---|---|---|
| `RatesAutoPolicy` | §6 auto case | seven rows 151.42 / 65.84 / 26.06 / 90.09 / 185.75 / 11.40 / 19.00, net 549.56, fees 10.00, total 559.56 |
| `RatesTravelBelowMinimum` | §6 travel case | rows 28.69, `MIN_PREMIUM` 21.31, net 50.00, total 60.00, `MinimumPremiumApplied` true |
| `AppliesFactorsOnlyWhereDeclared` | auto case | `AUTO_TOWING` has no driver-age factor; `AUTO_COMP` has |
| `UsesLimitSetMultiplier` | BI 300/600 vs 100/200 | 151.42 vs 118.50 (0.90 multiplier) |
| `UsesDeductibleMultiplier` | comprehensive 150 vs 300 | 100.10 vs 90.09 |
| `PerMilleRate` | property A, sum insured 180,000, rate 1.1‰ | base 198.00 before factors |
| `PercentOfExposureRate` | trip cancellation, cost 2,600, 4.5 % | base 117.00 before factors |
| `PerPersonExposure` | travel medical, two travellers | base 36.00 (18.00 × 2) |
| `RoundsRowOnce` | any row whose product has more than two decimals | row premium is the half-away-from-zero rounding of the exact product |
| `IsDeterministic` | the auto case twice | identical snapshot, byte-identical serialisation |
| `MinimumIsItsOwnLine` | travel case | one `MINIMUM` adjustment; no row was edited |
| `FailsOnMissingFactor` | no value for the territory source | `rating.factor_missing` |
| `FailsOnValueOutsideBands` | vehicle age 200 | `rating.factor_band_unknown` |
| `FailsOnUnknownLimitSet` | `BI_999` | `rating.limit_unknown` |
| `FailsOnUnknownCatalogVersion` | `catalogVersion 99` | `rating.catalog_unknown` |
| `RejectsCatalogWithBandGap` | a factor with a hole between bands | `rating.config_invalid` at load |
| `RejectsCatalogWithNonPositiveMultiplier` | a band multiplier 0 | `rating.config_invalid` at load |
| `RejectsDerivedLimitWithoutBase` | B derived from A, A not selected | `rating.config_invalid` |
| `ReproducesSnapshot` | the document of a bound policy | every row and the total reproduced within 0.01 |
