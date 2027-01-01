# Product requirements document

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Release scope and priorities
| ID | Priority | Requirement | Acceptance |
|---|---|---|---|
| FR-01 | P0 | Organization onboarding and staff invitation | Admin creates provider/insurer; invite restricted to assigned org |
| FR-02 | P0 | Login, logout, verification, MFA for privileged users | Session revocable; privileged access requires MFA |
| FR-03 | P0 | Insurance plans, versions, tariff rules, enrollment | Effective dates immutable once used; coverage check reproducible |
| FR-04 | P0 | Provider network and permitted plan relationships | Uncontracted provider cannot submit or inspect insurer data |
| FR-05 | P0 | Eligibility verification | Authorized provider receives only minimum necessary coverage result |
| FR-06 | P0 | Claim draft, items, attachments, submission | Validated total and immutable submitted revision; receipt |
| FR-07 | P0 | Review queue and assignment | Insurer sees claims addressed to it; review decision requires reason |
| FR-08 | P0 | Requests for information, resubmission, appeals | Versioned history; prior decisions preserved |
| FR-09 | P0 | Simulated settlement and reconciliation | Approver distinct from reviewer where required; duplicate payment prevented |
| FR-10 | P0 | Audit and notification | Events for access and mutation; no sensitive payload in notification |
| FR-11 | P1 | AI extraction and an auditable workflow | Schema-validated evidence, human correction, provider failure fallback |
| FR-12 | P1 | Risk scoring and explainable flags | Model version and reasons; no automatic denial |
| FR-13 | P1 | Dashboard and scoped conversational analytics | Server-enforced tenant and aggregation rules |
| FR-14 | P1 | Member self-service | Only own claims and enrollment; no other member data |
| FR-15 | P1 | Platform operations dashboard | Metadata by default, audited break-glass for permitted exceptional cases |
| FR-16 | P2 | Android app with every function of the website for all roles (widened by the owner, 1 January 2027) | MR-01 to MR-10 in `evidence/phase-09/01-mobile-product-requirements.md`; same API controls |

## Added by the eye care upgrade and EC-02 (built and accepted, 29 December 2026 to 1 January 2027)
| Part | Requirement | Acceptance |
|---|---|---|
| UX-02 | Clinics and insurers can request access | A person checks each request; a request alone gives no rights |
| EC-01a | Benefits with a money limit, pieces per months, and fixed shares | The database never allows more than what is left |
| EC-01b | A clinic sees all benefits of one confirmed patient before care | Recorded first; no dates or places of earlier care; the patient sees who asked |
| EC-01c | The insurer can ask to agree before treatment | A person decides; the benefit is set aside; one approval, one claim; urgent care never waits |
| EC-02 S2a | One visit connects check, authorizations and claim | Nothing is typed twice; several authorizations for one claim; only the clinic sees visits |
| EC-02 S2b | Verified parents or guardians see a child under 18 | Only the insurer links; it ends by itself on the 18th birthday; a parent can appeal; staff never handle their own child's claims |
| EC-02 S3 | A clinic writes down answers of insurers outside ZubeClaim | Never called approved; a colleague checks; no link to decisions or payments; one list for all work |
| EC-02 S4a | Front desk, insurance desk and billing; one list of work | Each person sees only what the work needs; nobody loses access on the day of the update; work is taken by one person and never blocks another |
| EC-02 S4b | How long an insurer may take, treatment before an answer, files on a request, taking an approval back | Nothing is approved by silence; both sides see the same clock; what two approved, two take back |
| EC-02 S5 | A cost estimate before care, with one other choice; "Is this claim complete?" | Same calculation as the claim; never a promise; the patient sees it, the insurer does not; the check only advises |
| EC-02 S1 | Limits inside limits, money per number of months, a pair of glasses counted by one frame and two lenses, right or left eye | Every page gives the same numbers; old plans calculate as before; a renewal never forgets use by accident |
| EC-02 S6a | What is unpaid and how old it is, what arrived, differences, reasons and answer times | Own notes of the clinic; nothing is paid or changed; only Billing |
| EC-02 S6b | Bills to outside insurers, what arrived for them, reasons and answer times | Nothing is expected without a noted bill; no link to claims; counted apart; only Billing |

FR-16, the Android app, is the only requirement above that has not been started.
Acceptance criteria of EC-02: `evidence/ec-02/09-acceptance-criteria.md`.
## Workflows and edge cases
Expired coverage, network mismatch, exhausted limit, missing item evidence, duplicate submission, partial approval, information requested, revised claim, appeal, concurrent adjudication, settlement failure/retry and reversal. A human reviewer may deny for configured policy reasons only, with explanation and appeal pathway. No automatic denial based on fraud flags.
## Non-functional requirements (design targets, not results)
NFR-01 deny-by-default authorization; NFR-02 no production secrets in repo; NFR-03 accessible keyboard/contrast and mobile responsive; NFR-04 p95 under 500 ms for simple seeded local reads excluding cold starts/AI, measure and report hardware; NFR-05 asynchronous extraction with visible status; NFR-06 idempotent writes and backup restore drill; NFR-07 log correlation and redaction; NFR-08 use free tiers within approved terms and quotas.
## MVP demonstration
Create fictional insurer and two providers, enroll member, check eligibility, submit a claim, view human review, request more information, approve eligible amount, simulate settlement, and show rejected cross-tenant request and audit evidence. AI and mobile added only after core works.
