# API contracts

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Base /api/v1, JSON, OpenAPI generated, bearer token for native clients or secure same-origin web cookie with antiforgery on mutations. Every operation authenticates and authorizes resource; no client-supplied tenant authority.
| Method/path | Actor | Notes |
|---|---|---|
| POST /auth/login, /auth/logout | user | Rate limit, MFA flow, revocation; use Identity APIs with secure configuration |
| GET /me; POST /me/active-org | user | Membership lookup/verified switch |
| POST /organizations; POST /organizations/{id}/invitations | scoped admin | No arbitrary role elevation |
| POST /plans; POST /plans/{id}/versions; POST /plan-versions/{id}/publish | insurer | Validate effective dates, immutable publish |
| POST /enrollments; POST /contracts | insurer | Scoped provider relationship |
| POST /eligibility/checks | provider | Minimal output, rate limit |
| POST /claims; PATCH /claims/{id}/draft | provider | Idempotency key, expected revision |
| POST /claims/{id}/documents | provider | Stream to quarantine; size/type limits |
| POST /claims/{id}/submit | provider | Immutable revision, 202 if queued |
| GET /claims; GET /claims/{id} | authorized party | Cursor pagination, filters, minimal DTO |
| POST /claims/{id}/assign; POST /claims/{id}/request-info | insurer reviewer | State and role |
| POST /claims/{id}/resubmit | provider | New revision |
| POST /claims/{id}/decisions; POST /claims/{id}/appeals | reviewer decides; clinic or member appeals | Human action, reason, version |
| POST /settlements; POST /settlements/{id}/authorize; POST /settlements/{id}/reconcile | settlement roles | Simulation only, distinct actors |
| POST /claims/{id}/ai-jobs; GET /ai-jobs/{id} | permitted reviewer | Async, limits, findings not decisions |
| GET /analytics/summary; POST /analytics/questions | scoped role | Allowlisted metrics, no arbitrary SQL |
| GET /audit/events | authorized auditor | Scoped, redacted and paginated |
Use RFC-style ProblemDetails, 400 invalid, 401 unauthenticated, 403 forbidden or 404 to avoid existence leakage, 409 concurrency/state conflict, 422 business validation (consistent documented choice), 429 rate limited, 503 dependency unavailable. Never leak stack traces. Idempotency key scoped to actor org/operation, hash normalized request; replay same response, reject differing payload. ETag/If-Match or explicit version. 
## Built so far
The table above is the original plan; where it differs, this section and the endpoint classes in `ZubeClaim.Api/Endpoints` are right. An OpenAPI description is not generated yet, and there are no bearer tokens: only the website's cookie works today.

Sign-in and organizations (Phase 02); plans, versions, services, contracts, members, enrollments and eligibility checks (Phase 03). Claims (Phase 04): create from a coverage check with an `Idempotency-Key`, set content, submit, cancel, appeal; take, ask, decide, release; documents are sent as the raw file and opened as a download; notices. Payments (Phase 05): accept and confirm a decision; list payable claims; prepare, authorize, check, cancel and reverse a settlement; ledger; `POST /reconciliations` compares all payments of the insurer, in place of a reconcile step per settlement; the second-approval amount. Money is a decimal string with a currency. A conflict such as overlapping dates answers 409; a broken business rule answers 422 with an explanation. A clinic without a contract gets 404.

Portals (Phase 06): `/my/coverage`, `/my/claims`, `/my/claims/{id}` and its `/appeal` for the insured person, after two-step sign-in; `/insured-members/{id}/account` to invite a member or end access; `/dashboard`; `/audit?before=&area=` (in place of `/audit/events`); `/platform` with `/organizations/{id}/status` and `/reset-administrator`. The dashboard replaces `/analytics/summary` until Phase 08.

Hints (Phase 07), for reviewers and auditors: `/claims/{id}/hints`; for the reviewer who holds the claim: `/hints/{hintId}/answer`, `/readings/{valueId}/correction` and `/hints/retry` below the claim. Assistants (Phase 08): `POST` and `GET /claims/{id}/summary` for reviewers, reading also for auditors; `/questions` and `/questions/measure` for administrators and auditors.

Requests for access (UX-02): `POST /access-requests` is public and answers 202, 429, 503 or, when switched off, 404. For the platform operator: `GET /platform/access-requests`, `/{id}/approve` with a `verification`, `/{id}/refuse` with a `reason`, and `/platform/organizations/{id}/invitation` to invite the first administrator again. `POST /organizations` now also needs a `verification`. All addresses with their rules: `access-rules.txt` in the tests.

Benefits (EC-01a): `POST /plan-versions/{id}/benefits`, `DELETE /plan-versions/{id}/benefits/{benefitId}` and `POST /plan-versions/{id}/copy` for the insurer's administrator, only in a draft. Services take an optional `memberFixed`, `category` and `benefitId`. A coverage answer may say `BenefitUsedUp` or `isPartlyUsed`; then it promises no share. For the insurer, claim lines also carry `suggested` and what is left of the `benefit`.

Benefits before care (EC-01b): `POST /eligibility/benefits` for clinic staff with two-step sign-in, `GET /my/cover-checks` for the insured person, and `benefits` inside `GET /my/coverage`. A coverage answer may now also say `YearlyLimitUsedUp`.

Optical limits (EC-02 S1): benefits take an optional `counting` (Pieces, Pairs), `moneyMonths`, `largerId`, `isLarger`, `continuesEarlierUse` and `continues`; services take `part` and `asksEye`; lines of claims and requests take `eye`. What is left also carries `framesLeft`, `lensesLeft` and `larger`. `GET /plan-versions/{id}/restarts` lists limits that a renewal would start again; `POST /plan-versions/{id}/publish` refuses then, unless it says `acceptRestarts`. Everything is optional, so older requests still work.

Duties and work (EC-02 S4a): `GET /work`, `GET /work/colleagues/{kind}`, and `POST /work/{kind}/{id}/take`, `/give-back` and `/pass` for every duty of a clinic; `GET /claims/{id}/money` and `POST /claims/{id}/accept` for billing and the insurance desk; `POST /me/duties` for a clinic's administrator. Invitations and `PATCH /organizations/{id}/staff/{membershipId}` take `duties`; `GET /me` and the staff list return them. Which duty opens which address is in `backend/tests/ZubeClaim.Tests/Security/access-rules.txt`.

Waiting for an insurer (EC-02 S4b): requests carry a `clock` and `isTreated`. For the insurance desk: `POST /authorizations/{id}/treated`, `/treated/{noteId}/revoke`, `/files`, `/files/{fileId}/scan` and `DELETE /files/{fileId}`. `GET /files/{fileId}/content` also for reviewers of that insurer. For reviewers: `POST /authorizations/{id}/withdraw` (answers `isWithdrawn`; false means that a second reviewer must agree) and `/withdraw/answer`. `GET` and `POST /insurer-settings/answer-time` with `hours` and `lateDays`.

Cost estimates (EC-02 S5), for the front desk and the insurance desk with two-step sign-in: `GET` and `POST /visits/{id}/quotations` (`version`, and `other` for a second choice), `POST /visits/{id}/quotations/{quotationId}/choose` with `option` 1 or 2. For the patient: `GET /my/quotations`, and the same for a child. `GET /claims/{id}/readiness` for the insurance desk lists gaps with `kind`, `stops`, `codes` and `until`, while the claim can still change.

Money for clinics (EC-02 S6a), only for Billing with two-step sign-in: `GET /clinic-money` (sums by group and age, differences, reasons, answer times; no patients), `GET /clinic-money/claims` (at most the 500 oldest), `GET` and `POST /clinic-money/received` (header `Idempotency-Key`; `insurerId`, `amount`, `arrivedOn`, `way`, `reference`, `claims`, `isAnother`), `POST /clinic-money/received/{id}/take-back` with a `reason`. 409 means that the money looks already noted, or that the note cannot be written.

Money from outside insurers (EC-02 S6b), also only for Billing with two-step sign-in: `GET /clinic-money/outside` (sums by age, answers without a bill, differences, reasons, answer times; no patients), `GET /clinic-money/outside/records` (what can be billed and what is open), `GET` and `POST /clinic-money/outside/bills` (`recordId`, `amount`, `sentOn`), `GET` and `POST /clinic-money/outside/received` (as above, with `bills`), and `/take-back` for a bill or a note. Both `POST` need an `Idempotency-Key`. 409 also means that the record already has a bill, or that money is noted for a bill.

Outside insurers (EC-02 S3), for the insurance desk only: `GET /outside-insurers`; for the clinic's administrator `POST /outside-insurers` and `/outside-insurers/{id}/close`; `GET` and `POST /outside-records` (with an `Idempotency-Key`), `GET /outside-records/{id}` (since S6b with the optional `askedAt` and `refusal`), `POST /outside-records/{id}/check`, `/doubt` and `/end`, and `/outside-records/{id}/files` with `/scan`, `/content` and `DELETE`.

Families (EC-02 S2b): `GET /my/children`, and the same pages about one child under `/my/children/{childId}`: `coverage`, `claims`, `claims/{id}`, `claims/{id}/appeal`, `authorizations` and `cover-checks`. A child without a valid link is "not found". For the insurer's administrator: `GET` and `POST /guardian-links`, and `POST /guardian-links/{id}/end`. Steps and history now carry `byGuardian`.

Visits (EC-02 S2a), for clinic staff only: `GET /visits`, `GET /visits/{id}`, `GET /visits/{id}/services`, `POST /visits` from a coverage check, and `POST /visits/{id}/content`, `/check`, `/authorizations`, `/claim` and `/close`. `POST /claims/{id}/authorization` now adds one of several authorizations, or removes it with `remove`; claims return `authorization.linked`, `missing` and `choose`.

Authorizations (EC-01c): `GET /authorizations`, `GET /authorizations/{id}`, `GET /authorizations/services/{checkId}`, `POST /authorizations` with an `Idempotency-Key`, and the steps `answer`, `cancel`, `take`, `ask`, `decisions`, `confirm` and `release`. For a claim: `GET /claims/{id}/authorizations` and `POST /claims/{id}/authorization`. For the insurer: `GET` and `POST /insurer-settings/authorization-days`. For the insured person: `GET /my/authorizations`. Changes need the version the person has seen; an older one gets 409.

The reading service has its own internal addresses `/v1/read` and `/v1/score` on port 8072 and is never reachable through the website.
## Example
POST /claims with member enrollment ID, serviceDate, items (serviceCode, quantity, unitAmount decimal string, currency NGN) and optional eligibilityCheckId. Server resolves provider/insurer, validates and derives totals; returns id, draft version, state. No bank account or identifiable data in sample.
