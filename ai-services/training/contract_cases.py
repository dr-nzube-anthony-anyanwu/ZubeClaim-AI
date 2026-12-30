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
            "items": [{"code": i.code, "quantity": i.quantity, "unitPrice": str(i.unit_price), "planPrice": str(i.plan_price),
                       **({"eye": i.eye} if i.eye != "NotStated" else {}), **({"part": i.part} if i.part != "None" else {})} for i in c.items]}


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
    # Eyes and parts of glasses do not exist in the made-up world either.
    def scan(name: str, *lines: tuple[str, str, str]) -> Claim:
        return Claim(name, "SYN-MEM-0001", "ZC-Fictional Clinic 01", day,
                     tuple(Item(code, 1, Decimal("9000.00"), Decimal(10000), eye, part) for code, eye, part in lines), Decimal("8100.00"))
    right, left, both = (scan(e, ("OCT", e, "None")) for e in ("Right", "Left", "Both"))
    glasses, frame = scan("G", ("SPECS", "NotStated", "CompleteGlasses")), scan("F", ("FRAME", "NotStated", "Frame"))
    for now, earlier in ((right, [left]), (right, [right]), (right, [both]), (scan("RL", ("OCT", "Right", "None"), ("OCT", "Left", "None")), []),
                         (scan("RB", ("OCT", "Right", "None"), ("OCT", "Both", "None")), []), (glasses, [frame]), (frame, [glasses]), (frame, []), (glasses, []),
                         (scan("GF", ("SPECS", "NotStated", "CompleteGlasses"), ("LENS", "Both", "Lens")), [])):
        chosen.append({"claim": _claim(now), "earlier": [_claim(e) for e in earlier], "hints": hints(now, earlier, LIMIT), "features": features(now, earlier)})
    return json.dumps({"rules": RULE_VERSION, "limit": str(LIMIT), "cases": chosen}, indent=1) + "\n"


if __name__ == "__main__":
    FILE.write_text(build())
