import time

import pytest
from fastapi.testclient import TestClient

from training.documents import make_bills, pdf

KEY = "a-key-only-for-tests-0123456789-abcdef"
FEATURES = {"schemaVersion": 1, "priceRatio": 1.0, "shareOfApprovalLimit": 0.05, "sameServiceLast30Days": 0, "memberClaimsLast30Days": 0,
            "clinicMemberClaimsLast7Days": 0, "daysSinceSameService": 90, "sameDaySameService": 0, "lines": 1, "largestQuantity": 1}


@pytest.fixture
def client(tmp_path, monkeypatch):
    (tmp_path / "key").write_text(KEY)
    monkeypatch.setenv("ZUBECLAIM_AI_KEY_FILE", str(tmp_path / "key"))
    from zubeclaim_ai.app import app

    with TestClient(app) as started:
        yield started


@pytest.mark.parametrize("headers", [{}, {"X-Zubeclaim-Key": ""}, {"X-Zubeclaim-Key": KEY[:-1]}, {"X-Zubeclaim-Key": KEY + "x"}, {"Authorization": f"Bearer {KEY}"}])
def test_strangers_are_refused_everywhere(client, headers):
    assert client.post("/v1/read", content=b"%PDF-1.7", headers=headers).status_code == 401
    assert client.post("/v1/score", json=FEATURES, headers=headers).status_code == 401


def test_only_the_needed_addresses_exist(client):
    from zubeclaim_ai.app import app

    assert sorted(r.path for r in app.routes) == ["/health", "/v1/read", "/v1/score"]
    assert client.get("/docs").status_code == client.get("/openapi.json").status_code == 404


def test_reads_a_document_and_refuses_other_files(client):
    headers = {"X-Zubeclaim-Key": KEY}
    answer = client.post("/v1/read", content=pdf(make_bills(1)[0]), headers=headers)
    assert (answer.status_code, answer.json()["status"]) == (200, "Read")
    assert client.post("/v1/read", content=b"MZ a program", headers=headers).status_code == 415
    assert client.post("/v1/read", content=b"%PDF-" + b"0" * (10 * 2**20), headers=headers).status_code == 413


def test_a_document_that_takes_too_long_is_stopped(client, monkeypatch):
    monkeypatch.setattr("zubeclaim_ai.app.SECONDS", 0.05)
    started = time.monotonic()
    answer = client.post("/v1/read", content=pdf(make_bills(1)[0], 50), headers={"X-Zubeclaim-Key": KEY})
    assert answer.json()["status"] == "TookTooLong"
    assert time.monotonic() - started < 10


def test_score_explains_itself_and_accepts_only_the_known_numbers(client):
    headers = {"X-Zubeclaim-Key": KEY}
    answer = client.post("/v1/score", json=FEATURES, headers=headers).json()
    assert 0 <= answer["score"] <= 1
    assert len(answer["contributions"]) == len(FEATURES) - 1
    assert "not a decision" in " ".join(answer["warnings"])
    for wrong in ({**FEATURES, "memberName": "Someone"}, {**FEATURES, "priceRatio": -1}, {**FEATURES, "lines": "1"}, {**FEATURES, "schemaVersion": 2}):
        assert client.post("/v1/score", json=wrong, headers=headers).status_code == 422


def test_a_changed_model_file_is_refused(tmp_path):
    from zubeclaim_ai.scoring import MODELS, Model

    for name in ("claims-model.json", "claims-model.sha256"):
        (tmp_path / name).write_bytes((MODELS / name).read_bytes())
    Model(tmp_path)
    changed = (tmp_path / "claims-model.json").read_text().replace('"intercept": ', '"intercept": 1')
    (tmp_path / "claims-model.json").write_text(changed)
    with pytest.raises(ValueError, match="checksum"):
        Model(tmp_path)


@pytest.mark.parametrize("key", ["", "short"])
def test_the_service_does_not_start_without_a_good_key(tmp_path, monkeypatch, key):
    (tmp_path / "key").write_text(key)
    monkeypatch.setenv("ZUBECLAIM_AI_KEY_FILE", str(tmp_path / "key"))
    from zubeclaim_ai.app import app

    with pytest.raises(RuntimeError), TestClient(app):
        pass
