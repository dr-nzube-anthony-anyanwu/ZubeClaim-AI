"""The clear rules, the same as HintRules.cs. contract/hint-cases.json keeps the two versions equal."""

from collections.abc import Iterable
from dataclasses import dataclass
from datetime import date
from decimal import Decimal

RULE_VERSION = "hints-2"


@dataclass(frozen=True)
class Item:
    code: str
    quantity: int
    unit_price: Decimal
    plan_price: Decimal | None  # None when the plan does not list the service
    eye: str = "NotStated"
    part: str = "None"


@dataclass(frozen=True)
class Claim:
    id: str
    member: str
    clinic: str
    day: date
    items: tuple[Item, ...]
    expected: Decimal  # what the insurer would pay if the claim were approved as sent


def _overlap(one: str, other: str) -> bool:
    """Only right and left certainly do not overlap."""
    return {one, other} != {"Right", "Left"}


def _may_overlap(claim: Claim, same_day: list[Claim]) -> bool:
    named = ("Right", "Left", "Both")
    lines = claim.items
    eyes = any(a.code == b.code and a.eye in named and b.eye in named and _overlap(a.eye, b.eye)
               for n, a in enumerate(lines) for b in lines[n + 1:])
    every = [*lines, *(i for o in same_day for i in o.items)]

    def has(some: Iterable[Item], complete: bool) -> bool:
        return any(i.part == "CompleteGlasses" if complete else i.part in ("Frame", "Lens") for i in some)

    return eyes or (has(lines, True) and has(every, False)) or (has(lines, False) and has(every, True))


def hints(claim: Claim, earlier: list[Claim], limit: Decimal) -> dict[str, str]:
    """Earlier holds claims of the same member at the same insurer, from the 30 days before the service date and the
    same day, without refused and cancelled ones. The answer is a cue to look, never proof."""
    found: dict[str, str] = {}

    def shares_code(other: Claim) -> bool:
        return any(a.code == b.code and _overlap(a.eye, b.eye) for a in claim.items for b in other.items)

    if any(o.clinic == claim.clinic and o.day == claim.day and shares_code(o) for o in earlier):
        found["SameBillTwice"] = "Strong"
    elif any(shares_code(o) and (o.day == claim.day or (
            o.clinic == claim.clinic and (claim.day - o.day).days == 1 and total(o) == total(claim))) for o in earlier):
        found["SimilarBill"] = "Notice"

    ratio = price_ratio(claim)
    if ratio >= 2:
        found["PriceFarAbovePlan"] = "Strong"
    elif ratio >= Decimal("1.7"):
        found["PriceFarAbovePlan"] = "Notice"

    if len(earlier) >= 8:
        found["ManyVisits"] = "Notice"

    if limit * Decimal("0.9") <= claim.expected <= limit:
        found["JustBelowSecondApproval"] = "Notice"
    near = [o for o in earlier if o.clinic == claim.clinic and (claim.day - o.day).days <= 7]
    if near and claim.expected <= limit < claim.expected + sum((o.expected for o in near), Decimal(0)):
        found["SplitBill"] = "Strong"
    if _may_overlap(claim, [o for o in earlier if o.day == claim.day]):
        found["MayOverlap"] = "Strong"
    return found


def total(claim: Claim) -> Decimal:
    return sum((i.unit_price * i.quantity for i in claim.items), Decimal(0))


def price_ratio(claim: Claim) -> Decimal:
    return max((i.unit_price / i.plan_price for i in claim.items if i.plan_price), default=Decimal(0))
