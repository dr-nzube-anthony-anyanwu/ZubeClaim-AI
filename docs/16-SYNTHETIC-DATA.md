# Synthetic data plan

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Generator seed 42, configurable start date, output migration-safe seed data or CSV/JSON plus manifest. Fictional organization names prefixed ZC-Fictional, member IDs SYN-MEM-0001, non-deliverable example domains; no real national identifiers, real phones or actual providers. Generate correlated plan/enrollment/contract coverage, item tariffs, valid and invalid claims, revisions, reviews, simulated settlements, document PDFs with synthetic watermark, extraction ground truth and model labels.
## Suggested dataset
3 insurers, 12 providers (eye clinics, hospital, pharmacy, diagnostic center), 1,000 enrollments, 5,000 claims with dates and line items. Include compact 30-claim deterministic smoke set. Define exact duplicate and near duplicate scenarios, mismatched tariff, expired enrollment, missing docs, legitimate repeats, partial approval, appeal, settlement retry, and cross-tenant accounts. Seed flags intentionally for reproducible evaluation, keep labels outside model inputs.
## Data quality gates
Referential integrity, no overlaps where disallowed, decimal totals reconcile, no real PII, file scan, known sample counts, explainable synthetic distributions. Seed idempotent in dev/test only; refuse production environment. Provide reset command with confirmation only on named local synthetic DB. Preserve a gold set with expected rules and transitions.
