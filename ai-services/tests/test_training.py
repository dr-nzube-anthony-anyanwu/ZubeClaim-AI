from datetime import UTC, date, datetime
from decimal import Decimal

from training.contract_cases import FILE, build
from training.dataset import LIMIT, fingerprint, make
from training.demo import today
from training.evaluate import MODELS, main
from training.features import history
from training.rules import Claim, Item, hints

DAY = date(2026, 6, 10)


def claim(name="now", clinic="A", day=DAY, price="15000", expected="13500", code="CONSULT"):
    return Claim(name, "SYN-MEM-0001", clinic, day, (Item(code, 1, Decimal(price), Decimal(15000)),), Decimal(expected))


def test_the_same_seed_gives_the_same_claims_and_no_real_names():
    data = make(claims=800)
    assert fingerprint(data) == fingerprint(make(claims=800)) != fingerprint(make(43, claims=800))
    assert all(d.claim.member.startswith("SYN-MEM-") and d.claim.clinic.startswith("ZC-Fictional") for d in data)


def test_history_never_looks_into_the_future_or_at_another_insurer():
    data = make(claims=800)
    who = {d.claim.id: (d.insurer, d.claim.member) for d in data}
    for entry, earlier in zip(data, history(data), strict=True):
        assert all(o.day <= entry.claim.day and who[o.id] == who[entry.claim.id] and o.id != entry.claim.id for o in earlier)


def test_each_rule_fires_at_its_edge_and_not_before():
    assert hints(claim(), [], LIMIT) == {}
    assert hints(claim(), [claim("o")], LIMIT) == {"SameBillTwice": "Strong"}
    assert hints(claim(), [claim("o", code="XRAY")], LIMIT) == {}
    assert hints(claim(), [claim("o", clinic="B")], LIMIT) == {"SimilarBill": "Notice"}
    assert hints(claim(day=date(2026, 6, 11)), [claim("o")], LIMIT) == {"SimilarBill": "Notice"}
    assert hints(claim(day=date(2026, 6, 12)), [claim("o")], LIMIT) == {}
    assert hints(claim(price="25499"), [], LIMIT) == {}
    assert hints(claim(price="25500"), [], LIMIT) == {"PriceFarAbovePlan": "Notice"}
    assert hints(claim(price="30000"), [], LIMIT) == {"PriceFarAbovePlan": "Strong"}
    assert hints(claim(expected="224999.99"), [], LIMIT) == {}
    assert hints(claim(expected="225000"), [], LIMIT) == hints(claim(expected="250000"), [], LIMIT) == {"JustBelowSecondApproval": "Notice"}
    assert hints(claim(expected="250000.01"), [], LIMIT) == {}
    parts = [claim("o", day=date(2026, 6, 3), code="XRAY", expected="130000")]
    assert hints(claim(expected="130000"), parts, LIMIT) == {"SplitBill": "Strong"}
    assert hints(claim(expected="130000", day=date(2026, 6, 11)), parts, LIMIT) == {}


def test_training_again_gives_exactly_the_stored_model_and_report(tmp_path):
    main(tmp_path)
    for name in ("claims-model.json", "claims-model.sha256", "evaluation-claims.json"):
        assert (tmp_path / name).read_text() == (MODELS / name).read_text(), name


def test_contract_file_is_current():
    assert FILE.read_text() == build()


def test_a_pretend_bill_has_the_day_in_lagos_also_just_after_midnight():
    assert today(datetime(2026, 12, 31, 22, 59, tzinfo=UTC)) == date(2026, 12, 31)
    assert today(datetime(2026, 12, 31, 23, 0, tzinfo=UTC)) == date(2027, 1, 1)
