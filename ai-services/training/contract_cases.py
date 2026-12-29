"""Writes claims with the rules' answers. The C# tests must give the same answers for the same claims."""

import json
from pathlib import Path

from .dataset import LIMIT, make
from .features import features, history
from .rules import RULE_VERSION, Claim, hints

FILE = Path(__file__).resolve().parent.parent / "contract" / "hint-cases.json"


def _claim(c: Claim) -> dict:
    return {"clinic": c.clinic, "day": c.day.isoformat(), "expected": str(c.expected),
            "items": [{"code": i.code, "quantity": i.quantity, "unitPrice": str(i.unit_price), "planPrice": str(i.plan_price)} for i in c.items]}


def build() -> str:
    data = make(5, claims=2_000)
    chosen: list[dict] = []
    seen: dict[str, int] = {}
    for entry, earlier in zip(data, history(data), strict=True):
        answer = hints(entry.claim, earlier, LIMIT)
        key = ",".join(f"{k}:{v}" for k, v in sorted(answer.items()))
        if seen.get(key, 0) < 6:
            seen[key] = seen.get(key, 0) + 1
            chosen.append({"claim": _claim(entry.claim), "earlier": [_claim(e) for e in earlier], "hints": answer,
                           "features": features(entry.claim, earlier)})
    return json.dumps({"rules": RULE_VERSION, "limit": str(LIMIT), "cases": chosen}, indent=1) + "\n"


if __name__ == "__main__":
    FILE.write_text(build())
