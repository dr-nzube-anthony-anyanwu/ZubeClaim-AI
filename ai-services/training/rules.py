"""The clear rules, the same as HintRules.cs. contract/hint-cases.json keeps the two versions equal."""

from dataclasses import dataclass
from datetime import date
from decimal import Decimal

RULE_VERSION = "hints-1"


@dataclass(frozen=True)
class Item:
    code: str
    quantity: int
    unit_price: Decimal
    plan_price: Decimal | None  # None when the plan does not list the service


@dataclass(frozen=True)
class Claim:
    id: str
    member: str
    clinic: str
    day: date
    items: tuple[Item, ...]
    expected: Decimal  # what the insurer would pay if the claim were approved as sent


def hints(claim: Claim, earlier: list[Claim], limit: Decimal) -> dict[str, str]:
    """Earlier holds claims of the same member at the same insurer, from the 30 days before the service date and the
    same day, without refused and cancelled ones. The answer is a cue to look, never proof."""
    found: dict[str, str] = {}
    codes = {i.code for i in claim.items}

    def shares_code(other: Claim) -> bool:
        return bool(codes & {i.code for i in other.items})

    if any(o.clinic == claim.clinic and o.day == claim.day and shares_code(o) for o in earlier):
        found["SameBillTwice"] = "Strong"
    elif any(shares_code(o) and (o.day == claim.day or (
            o.clinic == claim.clinic and 0 < (claim.day - o.day).days <= 3 and total(o) == total(claim))) for o in earlier):
        found["SimilarBill"] = "Notice"

    ratio = price_ratio(claim)
    if ratio >= 2:
        found["PriceFarAbovePlan"] = "Strong"
    elif ratio >= Decimal("1.5"):
        found["PriceFarAbovePlan"] = "Notice"

    if len(earlier) >= 5:
        found["ManyVisits"] = "Notice"

    if limit * Decimal("0.9") <= claim.expected <= limit:
        found["JustBelowSecondApproval"] = "Notice"
    near = [o for o in earlier if o.clinic == claim.clinic and (claim.day - o.day).days <= 7]
    if near and claim.expected <= limit < claim.expected + sum((o.expected for o in near), Decimal(0)):
        found["SplitBill"] = "Strong"
    return found


def total(claim: Claim) -> Decimal:
    return sum((i.unit_price * i.quantity for i in claim.items), Decimal(0))


def price_ratio(claim: Claim) -> Decimal:
    return max((i.unit_price / i.plan_price for i in claim.items if i.plan_price), default=Decimal(0))
