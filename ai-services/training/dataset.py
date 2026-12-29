"""Makes the pretend claims. The same seed always gives the same claims. Nothing here comes from real people.

An "unusual" label means only that this program planted a pattern. Honest claims that look odd are planted too: patients
who come often, corrected bills, and clinics that are simply expensive."""

import hashlib
import json
import random
from dataclasses import dataclass
from datetime import date, timedelta
from decimal import Decimal

from .rules import Claim, Item

GENERATOR_VERSION = "claims-2"
LIMIT = Decimal(250_000)
SERVICES = {"CONSULT": 15_000, "REFRACT": 9_000, "LABTEST": 12_500, "XRAY": 28_000, "PHYSIO": 11_000, "DENTAL": 35_000,
            "SCAN": 62_000, "MINORSURG": 145_000, "CATARACT": 270_000, "ADMISSION": 85_000}
COMMON = ("CONSULT", "REFRACT", "LABTEST", "PHYSIO", "XRAY", "DENTAL")


@dataclass(frozen=True)
class World:
    """How the pretend country behaves. A second, different one shows whether a model learned claims or only this program."""
    courses: float = 0.015  # honest courses of treatment, as a share of events
    clinic_prices: tuple[float, ...] = (0.9, 1.0, 1.0, 1.05, 1.15, 1.45)
    large_treatments: int = 4  # weight of expensive services, where a common one weighs 18
    honest_pairs: float = 0.03


FIRST = World()
OTHER = World(courses=0.05, clinic_prices=(0.8, 1.0, 1.3, 1.5, 1.6), large_treatments=12, honest_pairs=0.06)


@dataclass(frozen=True)
class Labelled:
    claim: Claim
    insurer: str
    pattern: str  # "" for an honest claim

    @property
    def unusual(self) -> bool:
        return self.pattern != ""


def make(seed: int = 42, claims: int = 5_000, first_day: date = date(2025, 1, 1), days: int = 540,
         world: World = FIRST) -> list[Labelled]:
    rng = random.Random(seed)
    clinics = [(f"ZC-Fictional Clinic {n:02}", rng.choice(world.clinic_prices)) for n in range(1, 13)]
    members = [(f"SYN-MEM-{n:04}", f"ZC-Fictional Insurer {n % 3 + 1}") for n in range(1, 1_001)]
    result: list[Labelled] = []

    def add(member, clinic, day, items, pattern="") -> Labelled:
        expected = sum((min(i.unit_price, i.plan_price or Decimal(0)) * i.quantity for i in items), Decimal(0)) * Decimal("0.9")
        made = Labelled(Claim(f"C{len(result):05}", member[0], clinic[0], day, tuple(items), expected.quantize(Decimal("0.01"))), member[1], pattern)
        result.append(made)
        return made

    def item(code, factor, quantity=1) -> Item:
        price = Decimal(round(SERVICES[code] * factor / 50) * 50).quantize(Decimal("0.01"))
        return Item(code, quantity, price, Decimal(SERVICES[code]))

    def usual(clinic):
        count = rng.choices((1, 2, 3), (70, 24, 6))[0]
        weights = [18 if c in COMMON else world.large_treatments for c in SERVICES]
        codes = dict.fromkeys(rng.choices(list(SERVICES), weights, k=count))
        return [item(c, clinic[1] * rng.uniform(0.92, 1.12), rng.choices((1, 2, 5), (92, 6, 2))[0]) for c in codes]

    while len(result) < claims:
        member, clinic, day = rng.choice(members), rng.choice(clinics), first_day + timedelta(rng.randrange(days))
        kind = rng.random()
        if rng.random() < world.courses:  # honest: a course of treatment with many visits
            code, gap = rng.choice(COMMON), rng.randint(1, 7)
            for visit in range(rng.randint(3, 8)):
                add(member, clinic, day + timedelta(visit * gap), [item(code, clinic[1])])
        elif rng.random() < world.honest_pairs:  # honest: two visits on one day, or a corrected bill
            add(member, clinic, day, usual(clinic))
            add(member, rng.choice(clinics), day + timedelta(rng.randint(0, 1)), usual(clinic))
        elif kind < 0.045:  # planted: the same bill again, sometimes changed a little
            first = add(member, clinic, day, usual(clinic))
            shift = rng.choices((0, 1, 2, 9), (45, 20, 20, 15))[0]
            change = Decimal(rng.choices(("1", "1.03", "0.97"), (60, 20, 20))[0])
            add(member, clinic, day + timedelta(shift), [Item(i.code, i.quantity, (i.unit_price * change).quantize(Decimal("0.01")), i.plan_price)
                                                         for i in first.claim.items], "repeated")
        elif kind < 0.062:  # planted: price raised, from hardly visible to extreme
            add(member, clinic, day, [item(i.code, clinic[1] * rng.uniform(1.25, 3.2), i.quantity) for i in usual(clinic)], "price")
        elif kind < 0.070:  # planted: one large bill cut into parts below the approval limit
            for part in range(rng.randint(2, 3)):
                add(member, clinic, day + timedelta(part * rng.randint(0, 4)), [item(rng.choice(("MINORSURG", "ADMISSION", "SCAN")), clinic[1], rng.choice((1, 2)))], "split")
        elif kind < 0.076:  # planted: visits that never happened
            for _ in range(rng.randint(4, 7)):
                add(member, clinic, day + timedelta(rng.randint(0, 25)), [item(rng.choice(COMMON), clinic[1])], "visits")
        else:
            add(member, clinic, day, usual(clinic))
    return sorted(result[:claims], key=lambda x: (x.claim.day, x.claim.id))


def fingerprint(data: list[Labelled]) -> str:
    text = json.dumps([(d.claim.id, d.claim.member, d.claim.clinic, d.claim.day.isoformat(), str(d.claim.expected), d.insurer, d.pattern,
                        [(i.code, i.quantity, str(i.unit_price)) for i in d.claim.items]) for d in data])
    return hashlib.sha256(text.encode()).hexdigest()
