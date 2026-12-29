"""Turns a claim into numbers. Only facts known on the day the claim arrives; never the decision or the payment."""

from decimal import Decimal

from zubeclaim_ai.scoring import FEATURES

from .dataset import LIMIT, Labelled
from .rules import Claim, price_ratio


def history(data: list[Labelled]) -> list[list[Claim]]:
    """For each claim, in order of arrival: the member's claims at the same insurer in the 30 days before."""
    known: dict[tuple[str, str], list[Claim]] = {}
    result = []
    for entry in data:
        past = known.setdefault((entry.insurer, entry.claim.member), [])
        result.append([c for c in past if 0 <= (entry.claim.day - c.day).days <= 30])
        past.append(entry.claim)
    return result


def features(claim: Claim, earlier: list[Claim]) -> dict[str, float]:
    codes = {i.code for i in claim.items}
    same = [o for o in earlier if codes & {i.code for i in o.items}]
    values = {
        "priceRatio": float(price_ratio(claim)),
        "shareOfApprovalLimit": float(claim.expected / LIMIT),
        "sameServiceLast30Days": len(same),
        "memberClaimsLast30Days": len(earlier),
        "clinicMemberClaimsLast7Days": sum(o.clinic == claim.clinic and (claim.day - o.day).days <= 7 for o in earlier),
        "daysSinceSameService": min(((claim.day - o.day).days for o in same), default=90),
        "sameDaySameService": sum(o.day == claim.day for o in same),
        "lines": len(claim.items),
        "largestQuantity": max(i.quantity for i in claim.items),
    }
    assert tuple(values) == FEATURES and Decimal(0) <= claim.expected  # noqa: S101 (a programming check, not input)
    return values
