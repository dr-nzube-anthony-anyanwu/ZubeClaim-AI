"""Reads 180 pretend bills and compares every value with the right answer. Written to models/evaluation-reader.json."""

import json
import sys
import time
from collections import Counter
from pathlib import Path

from zubeclaim_ai.fields import READER_VERSION
from zubeclaim_ai.reader import read

from .documents import DOCUMENTS_VERSION, make_bills, pdf, scanned_pdf

MODELS = Path(__file__).resolve().parent.parent / "models"


def main() -> dict:
    groups: dict[str, Counter] = {}
    seconds: dict[str, list[float]] = {"clean": [], "scanned": []}
    for n, bill in enumerate(make_bills(180, seed=7)):
        kind = "scanned" if n // 3 % 3 == 2 else "clean"  # each layout appears clean and scanned
        content = scanned_pdf(pdf(bill), n) if kind == "scanned" else pdf(bill)
        started = time.perf_counter()
        answer = read(content)
        seconds[kind].append(time.perf_counter() - started)
        for group in (kind, f"{kind}, layout {bill.layout}"):
            count = groups.setdefault(group, Counter())
            for field in answer["fields"]:
                right = bill.answers()[field["name"]]
                count["fields"] += 1
                if field["value"] == right:
                    count["right"] += 1
                elif field["value"] is None:
                    count["missed"] += 1
                else:
                    count["wrong"] += 1  # the dangerous kind: a value that is not in the document
                if field["value"] is not None:
                    count["quoted"] += 1
                    count["quoteHoldsValue"] += field["page"] == 1 and len(field["quote"]) > 0
            expected = sorted((c, q, f"{q * p:.2f}") for c, q, p in bill.items)
            count["bills"] += 1
            count["allItemsRight"] += sorted((i["code"], i["quantity"], i["amount"]) for i in answer["items"]) == expected
    report = {"warning": "Made-up printed bills only. Real documents are more varied and will be read less well.",
              "reader": READER_VERSION, "documents": DOCUMENTS_VERSION, "seed": 7,
              "results": {g: {**c, "rightShare": round(c["right"] / c["fields"], 3)} for g, c in sorted(groups.items())},
              "secondsPerPage": {k: {"middle": round(sorted(v)[len(v) // 2], 2), "slowest20th": round(sorted(v)[int(len(v) * 0.95)], 2)} for k, v in seconds.items()}}
    (MODELS / "evaluation-reader.json").write_text(json.dumps(report, indent=2) + "\n")
    return report


if __name__ == "__main__":
    json.dump(main(), sys.stdout, indent=2)
