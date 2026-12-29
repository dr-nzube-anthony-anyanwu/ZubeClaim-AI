"""Writes claims with the rules' answers. The C# tests must give the same answers for the same claims."""

import json
from datetime import date, timedelta
from decimal import Decimal
from pathlib import Path

from .dataset import LIMIT, make
from .features import features, history
from .rules import RULE_VERSION, Claim, Item, hints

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
    # Eight earlier visits are too rare in the made-up world, so the edge of that rule is written by hand.
    day = date(2026, 6, 30)
    visits = [Claim(f"V{n}", "SYN-MEM-0001", "ZC-Fictional Clinic 01", day - timedelta(3 * n),
                    (Item("PHYSIO", 1, Decimal("11000.00"), Decimal(11000)),), Decimal("9900.00")) for n in range(9, 0, -1)]
    now = Claim("V0", "SYN-MEM-0001", "ZC-Fictional Clinic 01", day, visits[0].items, visits[0].expected)
    for earlier in (visits[:7], visits[:8], visits):
        chosen.append({"claim": _claim(now), "earlier": [_claim(e) for e in earlier], "hints": hints(now, earlier, LIMIT), "features": features(now, earlier)})
    return json.dumps({"rules": RULE_VERSION, "limit": str(LIMIT), "cases": chosen}, indent=1) + "\n"


if __name__ == "__main__":
    FILE.write_text(build())
