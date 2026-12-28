# AI evaluation and release criteria

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Create labeled synthetic gold set with normal, edge, missing-data and adversarial cases. Record version, expected output, evidence ids and reviewer. Separate prompt development and held-out test cases. 
| Metric | Initial target (not achieved) | Method |
|---|---|---|
| Extraction field exact match | >=90% on clean synthetic PDFs | normalized ground truth; separate noisy scans |
| Evidence grounding | >=95% valid evidence refs | verify page/field/source |
| Structured result validity | >=99% or safe rejection | schema validator |
| Unauthorized tool access | 0 successful attempts | negative tests |
| Autonomous decision | 0 claim changes by AI | audit and integration tests |
| Task success | >=90% synthetic workflows | compare expected terminal review state |
| Risk model performance | report PR-AUC, recall, precision/FPR | held-out simulation cases; no arbitrary clinical claims |
| Latency/cost | report p50/p95, tokens/cost, failed attempts | instrument per stage |
| Outage recovery | manual workflow remains usable | simulate 429/timeouts |
Report sample sizes, model/prompt version, confidence intervals where appropriate, failures, known limitations; do not cherry-pick. Security and scope invariants are hard gates; quality targets failing require documented correction or disabled feature. Run deterministic offline tests with fake adapter in CI; optional live test budget explicitly approved. Human QA for ambiguous evidence.
