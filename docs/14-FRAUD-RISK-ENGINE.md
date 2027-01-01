# Fraud risk engine

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Start with exact duplicate hash and normalized provider/member/date/item checks; distinguish legitimate repeat visits, correction and resubmission. Build rule flags for abnormal frequency, unusual amount relative to configured tariff, conflicting line items and suspicious duplicate patterns. Flags are investigation cues, not proof of fraud.
## ML experiment
Synthetic dataset with explicit simulation labels; train transparent logistic regression baseline and IsolationForest anomaly ranking. Split by time and group provider/member as appropriate; prevent leakage (no decision outcome or post-settlement data as predictors). Compare rules-only baseline, evaluate precision/recall, average precision, false positive rate, calibration if probability is valid. Report class balance, split, confidence intervals when feasible; synthetic results do not prove real-world accuracy.
## Serving
Python FastAPI internal endpoint accepts minimized numeric features, schema version, returns risk score (not probability unless calibrated), model version, feature contributions, warnings and data completeness. No arbitrary deserialization of uploaded models; trusted checksummed artifact. Keep reproducible training seed, dataset generator version and dependency lock. SHAP/explanation only for supported model; otherwise interpretable coefficient/rule explanations. 
## Review
Threshold configured and justified on validation set, human review required, no automatic denial. Track false positives and drift; monitor performance by provider type and data completeness; never infer protected characteristics unnecessarily.

## As built (Phase 07)
Clear rules give the hints. A logistic regression adds a score that always counts as weak; the isolation forest was only measured for comparison. Numbers and limits: `evidence/phase-07/verification-report.md` and ADR-027.
