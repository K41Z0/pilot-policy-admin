#!/usr/bin/env python3
"""Check the policy schema, the sample policy document and its premium arithmetic.

    pip install jsonschema        # once
    python3 tools/validate-policy-schema.py

It checks that
  1. the schema is a valid JSON Schema 2020-12 document,
  2. docs/policy.sample.json validates against it,
  3. every premium row and the policy totals reproduce docs/rating-model-v1.md,
  4. the mutation cases below behave as the schema promises (structure only),
and it prints the invariants the schema cannot express, so a green run is not read as
"the domain rules are checked". Exit code 1 on any surprise.
"""
from __future__ import annotations

import copy
import json
import sys
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

from jsonschema import Draft202012Validator, FormatChecker

ROOT = Path(__file__).resolve().parent.parent
SCHEMA_PATH = ROOT / "docs" / "policy-schema-v1.json"
SAMPLE_PATH = ROOT / "docs" / "policy.sample.json"
CENT = Decimal("0.01")


def load(path: Path) -> dict:
    with path.open(encoding="utf-8") as handle:
        return json.load(handle)


def failures(validator: Draft202012Validator, document: dict) -> list[str]:
    return [
        f"{'/'.join(str(p) for p in error.absolute_path) or '<root>'}: {error.message}"
        for error in validator.iter_errors(document)
    ]


def without(document: dict, *path) -> dict:
    document = copy.deepcopy(document)
    node = document
    for key in path[:-1]:
        node = node[key]
    del node[path[-1]]
    return document


def with_value(document: dict, path: list, value) -> dict:
    document = copy.deepcopy(document)
    node = document
    for key in path[:-1]:
        node = node[key]
    node[path[-1]] = value
    return document


def check_premium_arithmetic(document: dict) -> list[str]:
    """Reproduce the rating contract of docs/rating-model-v1.md from the document alone."""
    premium = document["premium"]
    problems: list[str] = []

    for row in premium["rows"]:
        label = f"row {row['coverageCode']}"
        product = Decimal(1)
        for factor in row["factorsApplied"]:
            product *= Decimal(str(factor["multiplier"]))
        expected = (Decimal(str(row["base"])) * product
                    * Decimal(str(row["limitMultiplier"]))
                    * Decimal(str(row["deductibleMultiplier"]))).quantize(CENT, rounding=ROUND_HALF_UP)
        if expected != Decimal(str(row["premium"])):
            problems.append(f"{label}: premium is {row['premium']}, the formula gives {expected}")

    rows_total = sum((Decimal(str(r["premium"])) for r in premium["rows"]), Decimal(0))
    minimum = sum((Decimal(str(a["amount"])) for a in premium["adjustments"] if a["kind"] == "MINIMUM"), Decimal(0))
    fees = sum((Decimal(str(a["amount"])) for a in premium["adjustments"] if a["kind"] == "FEE"), Decimal(0))

    if Decimal(str(premium["net"])) != rows_total + minimum:
        problems.append(f"net is {premium['net']}, rows {rows_total} + minimum {minimum} gives {rows_total + minimum}")
    if Decimal(str(premium["fees"])) != fees:
        problems.append(f"fees is {premium['fees']}, the FEE adjustments give {fees}")
    expected_tax = (Decimal(str(premium["taxRate"])) * (Decimal(str(premium["net"])) + fees)).quantize(
        CENT, rounding=ROUND_HALF_UP)
    if Decimal(str(premium["tax"])) != expected_tax:
        problems.append(f"tax is {premium['tax']}, (net + fees) x taxRate gives {expected_tax}")
    expected_total = Decimal(str(premium["net"])) + fees + expected_tax
    if Decimal(str(premium["total"])) != expected_total:
        problems.append(f"total is {premium['total']}, net + fees + tax gives {expected_total}")
    if premium["minimumPremiumApplied"] != (minimum > 0):
        problems.append("minimumPremiumApplied disagrees with the MINIMUM adjustment")
    return problems


def check_references(document: dict) -> list[str]:
    """Referential integrity a schema cannot express but a document can be checked against."""
    problems: list[str] = []
    parties = [p["partyId"] for p in document["parties"]]
    objects = [o["objectId"] for o in document["objects"]]
    coverages = document["coverages"]

    for label, ids in (("partyId", parties), ("objectId", objects),
                       ("coverageId", [c["coverageId"] for c in coverages])):
        duplicates = {i for i in ids if ids.count(i) > 1}
        if duplicates:
            problems.append(f"duplicate {label}: {sorted(duplicates)}")

    named = [p for p in document["parties"] if "NAMED_INSURED" in p["roles"]]
    if len(named) != 1:
        problems.append(f"expected exactly one NAMED_INSURED party, found {len(named)}")

    for coverage in coverages:
        if coverage["appliesTo"] == "OBJECT" and coverage.get("objectId") not in objects:
            problems.append(f"{coverage['coverageCode']}: objectId does not name an object of this document")
        for limit in coverage["limits"]:
            derived = limit.get("derivedFrom")
            if derived and derived["coverageCode"] not in {c["coverageCode"] for c in coverages}:
                problems.append(f"{coverage['coverageCode']}: derivedFrom names a coverage that is not selected")

    for answer in document["underwriting"]["answers"]:
        if answer.get("partyId") is not None and answer["partyId"] not in parties:
            problems.append(f"answer {answer['questionCode']}: partyId does not name a party of this document")
        if answer.get("objectId") is not None and answer["objectId"] not in objects:
            problems.append(f"answer {answer['questionCode']}: objectId does not name an object of this document")

    for obj in document["objects"]:
        if obj["objectType"] == "TRIP":
            for traveller in obj["details"]["travellerPartyIds"]:
                if traveller not in parties:
                    problems.append(f"trip {obj['objectId']}: traveller {traveller} is not a party of this document")

    selected = {row["coverageCode"] for row in document["premium"]["rows"]}
    for coverage in coverages:
        if coverage["coverageCode"] not in selected:
            problems.append(f"{coverage['coverageCode']}: coverage has no premium row")
    for row in document["premium"]["rows"]:
        if row.get("objectId") is not None and row["objectId"] not in objects:
            problems.append(f"row {row['coverageCode']}: objectId does not name an object of this document")
    return problems


def main() -> int:
    schema, sample = load(SCHEMA_PATH), load(SAMPLE_PATH)

    Draft202012Validator.check_schema(schema)
    print(f"schema is valid JSON Schema 2020-12: {SCHEMA_PATH.name}")

    validator = Draft202012Validator(schema, format_checker=FormatChecker())
    problems = failures(validator, sample)
    if problems:
        print("FAIL sample does not validate against the schema:")
        for problem in problems:
            print(f"  - {problem}")
        return 1
    print(f"sample validates: {SAMPLE_PATH.name}")

    arithmetic = check_premium_arithmetic(sample)
    if arithmetic:
        print("FAIL the premium block of the sample does not add up:")
        for problem in arithmetic:
            print(f"  - {problem}")
        return 1
    print("sample premium reproduces the formula: rows, net, fees, tax and total agree")

    references = check_references(sample)
    if references:
        print("FAIL the sample has broken references:")
        for problem in references:
            print(f"  - {problem}")
        return 1
    print("sample references resolve: ids unique, one named insured, every coverage priced")

    unexpected_refs = 0
    second_party = copy.deepcopy(sample["parties"][0])
    second_party["partyId"] = "c4f1a7d2-1111-4b6e-9a3c-5d8e2f0b7a19"
    duplicate_coverage = with_value(sample, ["coverages", 1, "coverageId"], sample["coverages"][0]["coverageId"])
    reference_cases: list[tuple[str, dict, bool]] = [
        ("duplicate coverageId", duplicate_coverage, False),
        ("two named insured parties", with_value(sample, ["parties"], sample["parties"] + [second_party]), False),
        ("coverage without a premium row", without(sample, "premium", "rows", 0), False),
    ]
    for label, document, should_pass in reference_cases:
        got = not check_references(document)
        verdict = "ok" if got == should_pass else "UNEXPECTED"
        if got != should_pass:
            unexpected_refs += 1
        print(f"  [{verdict:>10}] reference case: {label}: expected "
              f"{'consistent' if should_pass else 'inconsistent'}, got {'consistent' if got else 'inconsistent'}")

    quote = copy.deepcopy(sample)
    quote["policy"] = {k: v for k, v in quote["policy"].items()
                       if k not in ("policyNumber", "boundAt", "issuedAt")} | {"status": "QUOTE"}
    bound = copy.deepcopy(sample)
    del bound["policy"]["issuedAt"]
    bound["policy"]["status"] = "BOUND"
    no_driver = copy.deepcopy(sample)
    no_driver["parties"][0]["roles"] = ["NAMED_INSURED"]

    cases: list[tuple[str, dict, bool]] = [
        ("quote without a policy number", quote, True),
        ("bound policy without issuedAt", bound, True),
        ("party without the DRIVER role needs no licence dates", no_driver, True),
        ("quote carrying a policy number", with_value(quote, ["policy", "policyNumber"], "AUTO-2026-000418"), False),
        ("bound policy without boundAt", without(bound, "policy", "boundAt"), False),
        ("issued policy without issuedAt", without(sample, "policy", "issuedAt"), False),
        ("unknown status", with_value(sample, ["policy", "status"], "CANCELLED"), False),
        ("missing schemaVersion", without(sample, "schemaVersion"), False),
        ("schemaVersion other than 1.0", with_value(sample, ["schemaVersion"], "2.0"), False),
        ("unknown top-level member", with_value(sample, ["endorsements"], []), False),
        ("policy number with an unknown line prefix",
         with_value(sample, ["policy", "policyNumber"], "HOME-2026-000417"), False),
        ("vehicle with a 16-character VIN",
         with_value(sample, ["objects", 0, "details", "vin"], "JTDBR32E72012345"), False),
        ("vehicle without usage", without(sample, "objects", 0, "details", "usage"), False),
        ("property attribute in a vehicle", with_value(sample, ["objects", 0, "details", "buildYear"], 1990), False),
        ("object coverage without objectId", without(sample, "coverages", 0, "objectId"), False),
        ("policy-level coverage carrying objectId",
         with_value(with_value(sample, ["coverages", 0, "appliesTo"], "POLICY"), ["coverages", 0, "objectId"],
                    "b1d4e2f6-0a37-4c85-9e11-7c3a5d9b2f68"), False),
        ("coverage without limits", without(sample, "coverages", 0, "limits"), False),
        ("percentage deductible above 100", with_value(
            with_value(sample, ["coverages", 3, "deductibles", 0, "type"], "PERCENT"),
            ["coverages", 3, "deductibles", 0, "amount"], 150), False),
        ("waiting-days deductible with a fraction", with_value(
            with_value(sample, ["coverages", 3, "deductibles", 0, "type"], "WAITING_DAYS"),
            ["coverages", 3, "deductibles", 0, "amount"], 3.5), False),
        ("organisation party with a personal name",
         with_value(with_value(sample, ["parties", 0, "partyType"], "ORGANIZATION"),
                    ["parties", 0, "legalName"], "SIA Example"), False),
        ("driver party without licence dates",
         without(with_value(sample, ["parties", 0, "roles"], ["NAMED_INSURED", "DRIVER"]),
                 "parties", 0, "licenseSince"), False),
        ("premium row without its factor list", without(sample, "premium", "rows", 0, "factorsApplied"), False),
        ("negative premium row", with_value(sample, ["premium", "rows", 0, "premium"], -1), False),
        ("total as a string", with_value(sample, ["premium", "total"], "559.56"), False),
        ("empty coverage list", with_value(sample, ["coverages"], []), False),
        ("empty answer list is allowed (no questions to answer)", with_value(sample, ["underwriting", "answers"], []), True),
    ]

    unexpected = 0
    for label, document, should_validate in cases:
        got = not failures(validator, document)
        verdict = "ok" if got == should_validate else "UNEXPECTED"
        if got != should_validate:
            unexpected += 1
        expected = "valid" if should_validate else "invalid"
        print(f"  [{verdict:>10}] {label}: expected {expected}, got {'valid' if got else 'invalid'}")

    print()
    print("not expressible in JSON Schema, and not checked above (enforced by the domain model and its tests):")
    for item in [
        "effectiveDate < expirationDate; quoteDate <= effectiveDate; boundAt <= issuedAt <= audit.updatedAt",
        "an answer's value matches the answerType of its question at questionVersion",
        "every coverageCode, factor band, limit and deductible exists in the catalog version named by policy.catalogVersion",
        "the coverages satisfy the line's validation rules (mandatory coverages, mutually exclusive coverages, forbidden combinations, deductible <= limit)",
        "a limit derived from another coverage carries the resolved percentage of that coverage's amount",
        "the premium equals the engine output for these selections (this script proves only that the document is internally consistent)",
    ]:
        print(f"  - {item}")

    if unexpected or unexpected_refs:
        print(f"\n{unexpected + unexpected_refs} case(s) did not behave as expected")
        return 1
    print("\nall cases behaved as expected")
    return 0


if __name__ == "__main__":
    sys.exit(main())
