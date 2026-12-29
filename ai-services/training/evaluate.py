"""Trains the simple model and compares it with the clear rules on claims neither has seen.

The question and the bar were written down before the first run:
  Does the learned score rank planted patterns better than the rules alone, on the last 20% of the time line?
  It counts as better only if average precision is higher AND the 95% interval of the difference, from 1,000 resamples
  of whole members, stays above zero. Otherwise the score is not shown to reviewers."""

import hashlib
import json
import sys
from pathlib import Path

import numpy as np
from sklearn.ensemble import IsolationForest
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import average_precision_score, precision_score, recall_score
from sklearn.preprocessing import StandardScaler

from zubeclaim_ai.scoring import FEATURES

from .dataset import GENERATOR_VERSION, LIMIT, fingerprint, make
from .features import features, history
from .rules import RULE_VERSION, hints

MODELS = Path(__file__).resolve().parent.parent / "models"
SEED = 42


def main(folder: Path = MODELS) -> dict:
    data = make(SEED)
    past = history(data)
    x = np.array([list(features(d.claim, p).values()) for d, p in zip(data, past, strict=True)])
    y = np.array([d.unusual for d in data])
    found = [hints(d.claim, p, LIMIT) for d, p in zip(data, past, strict=True)]
    by_rules = np.array([sum(2 if s == "Strong" else 1 for s in h.values()) for h in found], dtype=float)
    members = np.array([d.claim.member for d in data])
    patterns = np.array([d.pattern for d in data])

    first, second = int(len(data) * 0.6), int(len(data) * 0.8)  # by time: learn from the past, test on the future
    learn, choose, unseen = slice(0, first), slice(first, second), slice(second, None)
    scaler = StandardScaler().fit(x[learn])

    def fit(strength: float) -> LogisticRegression:
        return LogisticRegression(C=strength, class_weight="balanced", max_iter=5_000, random_state=SEED).fit(scaler.transform(x[learn]), y[learn])

    strengths = (0.01, 0.1, 1.0, 10.0)
    chosen = max(strengths, key=lambda c: average_precision_score(y[choose], fit(c).decision_function(scaler.transform(x[choose]))))
    model = fit(chosen)
    learned = model.decision_function(scaler.transform(x))
    forest = -IsolationForest(random_state=SEED, n_estimators=200).fit(scaler.transform(x[learn])).score_samples(scaler.transform(x))

    rng = np.random.default_rng(SEED)
    names = np.unique(members[unseen])
    places = {m: np.flatnonzero(members[unseen] == m) for m in names}
    gaps = []
    for _ in range(1_000):
        pick = np.concatenate([places[m] for m in rng.choice(names, len(names))])
        truth = y[unseen][pick]
        if truth.any():
            gaps.append(average_precision_score(truth, learned[unseen][pick]) - average_precision_score(truth, by_rules[unseen][pick]))
    low, high = np.percentile(gaps, [2.5, 97.5])

    # The cut for the model is chosen on the middle part: as many alarms there as the rules raise.
    alarms = int((by_rules[choose] >= 1).sum())
    cut = np.sort(learned[choose])[-alarms]

    def describe(score: np.ndarray, threshold: float) -> dict:
        flagged = score[unseen] >= threshold
        truth = y[unseen]
        return {"averagePrecision": round(float(average_precision_score(truth, score[unseen])), 3),
                "precision": round(float(precision_score(truth, flagged, zero_division=0)), 3), "recall": round(float(recall_score(truth, flagged)), 3),
                "falseAlarmRate": round(float((flagged & ~truth).sum() / (~truth).sum()), 3), "flagged": int(flagged.sum()),
                "recallByPattern": {str(p): round(float(flagged[patterns[unseen] == p].mean()), 2) for p in np.unique(patterns[unseen]) if p}}

    better = bool(low > 0 and describe(learned, cut)["averagePrecision"] > describe(by_rules, 1)["averagePrecision"])
    report = {
        "warning": "Made-up claims only. These numbers do not show how well this works on real claims.",
        "generator": GENERATOR_VERSION, "seed": SEED, "dataFingerprint": fingerprint(data), "rules": RULE_VERSION,
        "claims": {"learn": first, "choose": second - first, "unseen": len(data) - second, "unusualInUnseen": int(y[unseen].sum())},
        "unusualByPatternInUnseen": {str(p): int((patterns[unseen] == p).sum()) for p in np.unique(patterns[unseen]) if p},
        "unseen": {"rules": describe(by_rules, 1), "strongRulesOnly": describe(np.array([float("Strong" in h.values()) for h in found]), 1),
                   "learned": describe(learned, cut), "isolationForest": {"averagePrecision": round(float(average_precision_score(y[unseen], forest[unseen])), 3)}},
        "differenceInAveragePrecision": {"learnedMinusRules": [round(float(low), 3), round(float(high), 3)], "interval": "95%, resampling members"},
        "showLearnedScore": better,
    }
    artifact = json.dumps({"version": "claims-model-1", "kind": "logistic regression", "features": FEATURES, "generator": GENERATOR_VERSION,
                           "seed": SEED, "strength": chosen, "mean": [round(v, 6) for v in scaler.mean_.tolist()],
                           "scale": [round(v, 6) for v in scaler.scale_.tolist()], "weights": [round(v, 6) for v in model.coef_[0].tolist()],
                           "intercept": round(float(model.intercept_[0]), 6)}, indent=2) + "\n"
    folder.mkdir(exist_ok=True)
    (folder / "claims-model.json").write_text(artifact)
    (folder / "claims-model.sha256").write_text(hashlib.sha256(artifact.encode()).hexdigest() + "  claims-model.json\n")
    (folder / "evaluation-claims.json").write_text(json.dumps(report, indent=2) + "\n")
    return report


if __name__ == "__main__":
    json.dump(main(Path(sys.argv[1]) if len(sys.argv) > 1 else MODELS), sys.stdout, indent=2)
