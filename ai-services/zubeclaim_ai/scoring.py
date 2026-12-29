"""Applies the learned numbers. The model is plain JSON, so loading it can never run a program."""

import hashlib
import json
import math
from pathlib import Path

FEATURES = ("priceRatio", "shareOfApprovalLimit", "sameServiceLast30Days", "memberClaimsLast30Days", "clinicMemberClaimsLast7Days",
            "daysSinceSameService", "sameDaySameService", "lines", "largestQuantity")
MODELS = Path(__file__).resolve().parent.parent / "models"


class Model:
    def __init__(self, folder: Path = MODELS) -> None:
        content = (folder / "claims-model.json").read_bytes()
        if hashlib.sha256(content).hexdigest() != (folder / "claims-model.sha256").read_text().split()[0]:
            raise ValueError("The model file does not match its checksum.")
        model = json.loads(content)
        if tuple(model["features"]) != FEATURES:
            raise ValueError("The model expects other features.")
        self.version: str = model["version"]
        self._parts = list(zip(FEATURES, model["mean"], model["scale"], model["weights"], strict=True))
        self._start: float = model["intercept"]
        self._cut: float = model["standsOutFrom"]

    def score(self, features: dict[str, float]) -> dict:
        shares = {name: (features[name] - mean) / scale * weight for name, mean, scale, weight in self._parts}
        total = self._start + sum(shares.values())
        score = round(1 / (1 + math.exp(-max(-30.0, min(30.0, total)))), 4)
        return {"modelVersion": self.version, "score": score, "standsOut": score >= self._cut,
                "contributions": [{"feature": n, "share": round(s, 4)} for n, s in sorted(shares.items(), key=lambda x: -abs(x[1]))],
                "warnings": ["Trained on made-up claims only.", "A score is not a probability and not a decision."]}
