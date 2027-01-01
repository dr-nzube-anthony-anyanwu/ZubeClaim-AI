# Synthetic data plan

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Generator seed 42, configurable start date, output migration-safe seed data or CSV/JSON plus manifest. Fictional organization names prefixed ZC-Fictional, member IDs SYN-MEM-0001, non-deliverable example domains; no real national identifiers, real phones or actual providers. Generate correlated plan/enrollment/contract coverage, item tariffs, valid and invalid claims, revisions, reviews, simulated settlements, document PDFs with synthetic watermark, extraction ground truth and model labels.
## Suggested dataset
3 insurers, 12 providers (eye clinics, hospital, pharmacy, diagnostic center), 1,000 enrollments, 5,000 claims with dates and line items. Include compact 30-claim deterministic smoke set. Define exact duplicate and near duplicate scenarios, mismatched tariff, expired enrollment, missing docs, legitimate repeats, partial approval, appeal, settlement retry, and cross-tenant accounts. Seed flags intentionally for reproducible evaluation, keep labels outside model inputs.
## Data quality gates
Referential integrity, no overlaps where disallowed, decimal totals reconcile, no real PII, file scan, known sample counts, explainable synthetic distributions. Seed idempotent in dev/test only; refuse production environment. Provide reset command with confirmation only on named local synthetic DB. Preserve a gold set with expected rules and transitions.
## As built (after the eye care upgrade)
- **Demo data** (`scripts/setup-local-db.sh`): one platform, two providers and two insurers, with three published plans, a contract and enrolled members; plus a third insurer, ZC-Fictional Demo Mutual, with 30 claims for trying the hints.
- **Eye care example (EC-01a):** the plan ZC-Fictional Eye Care Plus with 11 services and 5 benefits, and one enrolled member. All values are made up and belong to no real HMO.
- **Authorization example (EC-01c):** the plan ZC-Fictional Eye Care Complete, where progressive lenses, OCT scans and laser treatment need the insurer's agreement first, and its member SYN-EYE-0001, born 1979-03-15. Laser treatment is large enough for a second reviewer.
- **Glasses example (EC-02 S1):** the plan ZC-Fictional Clear Sight in two versions, last year and now, with a larger limit for eye care and one pair of glasses in 24 months. Members SYN-GLASS-0001 (nothing used), 0002 (a pair bought last year) and 0003 (one lens replaced).
- **Visit example (EC-02 S2a):** SYN-VISIT-0001 in the plan Eye Care Complete, without any earlier care.
- **Family example (EC-02 S2b):** SYN-CHILD-0001, a child in the plan Eye Care Complete, and SYN-PARTNER-0001, an adult without a plan. No link is made, so that it can be tried.
- **Outside example (EC-02 S3):** ZC-Fictional Paper Health in the list of ZC-Fictional Eye Clinic, with the answers F-2001 (telephone) and F-2002 (portal), written down by nobody in particular so that the administrator can check them.
- **Duty example (EC-02 S4a):** invitations for `reception@eye-clinic.example` (front desk) and `billing@eye-clinic.example` (billing).
- **Waiting example (EC-02 S4b):** SYN-WAIT-0001 in the plan Eye Care Complete, with a request that was sent two hours before the example was added, so the insurer's hour is over. It needs a clinic administrator who has already joined.
- **Price example (EC-02 S5):** SYN-PRICE-0001, born 1982-11-05, in the plan Clear Sight, without any earlier care and without an estimate.
- **Money example (EC-02 S6a):** SYN-MONEY-0001, born 1977-02-09, in the plan Silver, with three claims of NGN 15,000, sent 100, 45 and 20 days before the example was made. Nothing is decided or paid.
- **Outside money example (EC-02 S6b):** three answers of ZC-Fictional Paper Health. F-4001: yes, NGN 36,000, care 40 days before the example was made. F-4002: yes to a part, NGN 20,000. F-4003: no, because a limit is reached. No bill and no money is noted, because only staff of the clinic can do that.
- **Training data** (`ai-services/training/dataset.py`, version claims-2, seed 42): 5,000 made-up claims by default, and a second, different world to test whether the model learned something general. It is generated when needed and never enters the database.
- **Documents** (`ai-services/training/documents.py`): bills in three layouts, typed and scanned.
- **Demonstrations (owner's wish, 30 December 2026):** each part of EC-02 adds fictional examples with steps in START-HERE.md. One complete demonstration story with a script belongs to Phase 10.
- There is no reset command. Deleting the local data needs the owner's approval.
