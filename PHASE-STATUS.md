# Phase status
Phase 00 is ACCEPTED. Phase 01 is ACCEPTED. Phase 02 is ACCEPTED. Phase 03 is ACCEPTED. Phase 04 is ACCEPTED. Phase 05 is ACCEPTED. Phase 06 is ACCEPTED. Phase 07 is ACCEPTED. Phase 08 is ACCEPTED. The eye care upgrade and EC-02 are ACCEPTED. The plan for Phase 09 is ACCEPTED; building is not authorized.
| Phase | Status | Evidence | Owner approval |
|---|---|---|---|
| 00 Environment readiness | ACCEPTED | Detailed reports are kept locally by the owner | Accepted by Dr. Anthony Anyanwu, 28 December 2026 |
| 01 Repository and secure foundation | ACCEPTED | [Verification report](evidence/phase-01/verification-report.md), [plan](evidence/phase-01/implementation-plan.md), [learning notes](evidence/phase-01/learning-notes.md) | Accepted by Dr. Anthony Anyanwu, 28 December 2026 |
| 02 Identity, organizations and tenant isolation | ACCEPTED | [Verification report](evidence/phase-02/verification-report.md), [learning notes](evidence/phase-02/learning-notes.md) | Accepted by Dr. Anthony Anyanwu, 28 December 2026 |
| 03 Insurance catalog, contracts and eligibility | ACCEPTED | [Verification report](evidence/phase-03/verification-report.md), [learning notes](evidence/phase-03/learning-notes.md) | Accepted by Dr. Anthony Anyanwu, 28 December 2026 |
| 04 Claims workflow and document security | ACCEPTED | [Verification report](evidence/phase-04/verification-report.md), [learning notes](evidence/phase-04/learning-notes.md) | Accepted by Dr. Anthony Anyanwu, 29 December 2026 |
| 05 Simulated settlement and reconciliation | ACCEPTED | [Verification report](evidence/phase-05/verification-report.md), [learning notes](evidence/phase-05/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| 06 Web portals and complete manual workflow | ACCEPTED | [Verification report](evidence/phase-06/verification-report.md), [learning notes](evidence/phase-06/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| 07 Document intelligence and fraud-risk ML | ACCEPTED | [Verification report](evidence/phase-07/verification-report.md), [learning notes](evidence/phase-07/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| 08 Agentic orchestration and analytics | ACCEPTED | [Verification report](evidence/phase-08/verification-report.md), [learning notes](evidence/phase-08/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| 09 Android mobile client | Plan ACCEPTED, building NOT_STARTED | [Plan](evidence/phase-09/README.md) | Plan accepted by the owner, 1 January 2027 |
| 10 Release hardening and portfolio evidence | NOT_STARTED | — | — |
## Eye care upgrade (between Phase 08 and Phase 09)
| Slice | Status | Evidence | Owner approval |
|---|---|---|---|
| UX-01 Design of the website and all signed-in pages | ACCEPTED | [Verification report](evidence/ux-01/verification-report.md), [learning notes](evidence/ux-01/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| UX-02 Requesting an account | ACCEPTED | [Verification report](evidence/ux-02/verification-report.md), [learning notes](evidence/ux-02/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| EC-01a Eye care benefits and limits | ACCEPTED | [Verification report](evidence/ec-01a/verification-report.md), [learning notes](evidence/ec-01a/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| EC-01b Benefits before care | ACCEPTED | [Verification report](evidence/ec-01b/verification-report.md), [learning notes](evidence/ec-01b/learning-notes.md) | Accepted by the owner, 29 December 2026 |
| EC-01c Digital authorization | ACCEPTED | [Verification report](evidence/ec-01c/verification-report.md), [learning notes](evidence/ec-01c/learning-notes.md) | Accepted by the owner, 30 December 2026 |

- 29 December 2026: the owner approved the eye care direction and authorized building UX-01 only, with these decisions: five slices with a stop after each; one free font stored in the project.
- 29 December 2026: UX-01 complete. 489 tests passed, 0 failed, 0 skipped, in two clean builds; seal test, live document test and all ten security scans passed. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 29 December 2026: **UX-01 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: "Create account" only explains the invitation process until UX-02, and Privacy and Terms are not legal documents. The owner also authorized pushing it.
- 29 December 2026: owner approved the UX-02 plan, including two database migrations after a tested backup, with these decisions: one platform operator approves with a recorded verification; personal details are kept for 30 days; no status page and no email; adding an organization by hand also needs a verification; the form is on by default and can be switched off.
- 29 December 2026: CI passed for UX-01 on commit `c07de43`.
- 29 December 2026: UX-02 complete. 513 tests passed, 0 failed, 0 skipped, in two clean builds, after a first attempt failed one browser test and led to two fixes. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 29 December 2026: **UX-02 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: the software cannot prove who somebody is and one person decides alone, and a patient attacker could fill the 100 open places. The owner also authorized pushing it.
- 29 December 2026: CI passed for UX-02 on commit `8b66c7f`.
- 29 December 2026: owner approved the EC-01a plan, including two database migrations after a tested backup, with these decisions: the insurer's part counts against a benefit limit; a fixed share is paid once per service line; pieces are counted; pieces also count after a renewal, money starts again; first decided, first served; no reviewer may go over a limit. "Needs authorization" moved to EC-01c.
- 29 December 2026: EC-01a complete. 541 tests passed, 0 failed, 0 skipped, in two clean builds, after a first attempt failed one test because the computer's clock jumped back; that weakness is fixed. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 29 December 2026: **EC-01a accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: claims decided before this change are not counted for "how often", and "used up" tells a clinic that the patient had the service before. The owner also authorized pushing it.
- 29 December 2026: CI passed for EC-01a on commit `59ee27f`.
- 29 December 2026: owner approved the EC-01b plan, including two database migrations after a tested backup, with these decisions: clinics may see price limits and exact remaining amounts of a confirmed patient; not when a benefit is free again; two-step sign-in for this page; patients see which clinics asked, for 12 months, without staff names; the simple check stays.
- 29 December 2026: EC-01b complete. 555 tests passed, 0 failed, 0 skipped, in two clean builds. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 29 December 2026: **EC-01b accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: what is left tells a clinic that earlier care was paid, and the software cannot know whether the patient is in the clinic. The owner also authorized pushing it.
- 29 December 2026: CI passed for EC-01b on commit `17da6eb`.
- 29 December 2026: owner approved the EC-01c plan, including two database migrations after a tested backup, with decisions E1 to E9: the existing claims reviewers decide; the same reviewer may decide the later claim; approvals last 30 days, adjustable from 7 to 90; the second-approval limit of claims applies; late requests up to 14 days after treatment, never automatic; an unused hold ends 14 days after the last day; after a refusal another reviewer decides; no attached files; without a needed authorization the plan allows nothing.
- 30 December 2026: EC-01c complete. 591 tests passed, 0 failed, 0 skipped, in two clean builds, after an earlier build failed one browser test that used the wrong calendar day just after midnight. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 30 December 2026: **EC-01c accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: an unused approval can block a benefit for up to 44 days, or 104 with the longest setting, and an insurer needs a second reviewer after a refusal or for a large amount. The owner also authorized pushing it. All five slices of the eye care upgrade are accepted.
- 30 December 2026: CI passed for EC-01c on commit `4bbc081`.
- 30 December 2026: all documents were compared with the code at the owner's request, and outdated statements were corrected.
- 30 December 2026: CI passed for the document update, commit `8f5734f`.

## EC-02 product expansion (before Phase 09)
| Part | Status | Evidence | Owner approval |
|---|---|---|---|
| EC-02 research and plan | ACCEPTED | [Research](evidence/ec-02/01-product-and-industry-research.md), [gaps](evidence/ec-02/03-gap-analysis.md), [roadmap](evidence/ec-02/08-implementation-roadmap.md) | Accepted by the owner, 30 December 2026 |
| S1 Honest optical limits | ACCEPTED | [Verification report](evidence/ec-02-s1/verification-report.md), [learning notes](evidence/ec-02-s1/learning-notes.md) | Accepted by the owner, 30 December 2026 |
| S2a One visit | ACCEPTED | [Verification report](evidence/ec-02-s2a/verification-report.md), [learning notes](evidence/ec-02-s2a/learning-notes.md) | Accepted by the owner, 31 December 2026 |
| S2b Parents and guardians | ACCEPTED | [Verification report](evidence/ec-02-s2b/verification-report.md), [learning notes](evidence/ec-02-s2b/learning-notes.md) | Accepted by the owner, 31 December 2026 |
| S3 Insurers outside ZubeClaim | ACCEPTED | [Verification report](evidence/ec-02-s3/verification-report.md), [learning notes](evidence/ec-02-s3/learning-notes.md) | Accepted by the owner, 31 December 2026 |
| S4a Duties and one list of work | ACCEPTED | [Verification report](evidence/ec-02-s4a/verification-report.md), [learning notes](evidence/ec-02-s4a/learning-notes.md) | Accepted by the owner, 31 December 2026 |
| S4b Waiting times | ACCEPTED | [Verification report](evidence/ec-02-s4b/verification-report.md), [learning notes](evidence/ec-02-s4b/learning-notes.md) | Accepted by the owner, 31 December 2026 |
| S5 Quotation | ACCEPTED | [Verification report](evidence/ec-02-s5/verification-report.md), [learning notes](evidence/ec-02-s5/learning-notes.md) | Accepted by the owner, 1 January 2027 |
| S6a Money, insurers on ZubeClaim | ACCEPTED | [Verification report](evidence/ec-02-s6a/verification-report.md), [learning notes](evidence/ec-02-s6a/learning-notes.md) | Accepted by the owner, 1 January 2027 |
| S6b Money, outside insurers | ACCEPTED | [Verification report](evidence/ec-02-s6b/verification-report.md), [learning notes](evidence/ec-02-s6b/learning-notes.md) | Accepted by the owner, 1 January 2027 |

- 30 December 2026: the owner authorized planning, research and gap analysis only.
- 30 December 2026: **EC-02 plan accepted by Dr. Anthony Anyanwu** in the Claude Code session, with these decisions: D1 build S1, S2 and S3, then decide again; D2 Phase 09 starts after S3 at the earliest; D3 the owner is unsure whether HMOs pay clinics different prices, so prices per clinic are left out; D4 clinics may record outside insurers, labelled and with made-up data only; D5 a second person compares the proof, without blocking care; D6 parents see children under 18 only; D7 no prescription values. D8 to D10 are open. Building is not authorized.
- 30 December 2026: the owner decided D3: build on the **assumption that an insurer pays every clinic the same price** for the same service. It is unconfirmed and can be changed later. The owner also asked for fictional data for testing and demonstrations.

- 30 December 2026: CI passed for the EC-02 plan on commit `54b5284`.
- 30 December 2026: owner approved the EC-02 S1 plan, including two database migrations after a tested backup, with decisions F1 to F7: glasses are counted by the parts of a pair, over all claims and clinics; unused parts may be used later; two levels of limits and the yearly limit; the larger limit counts money only; staff name the eye only when the plan asks; a new larger limit starts at zero while the use of the same benefit continues; same price for every clinic, unconfirmed. Added by the owner: possible double billing is pointed out without accusing anyone; no prescription values; a partly paid piece is used and a piece paid by the patient alone is not, as our own product rule; plain words for the eyes; no accidental reset by a new name; at least 150 random cases, two clinics at once, exact dates; no push without separate authorization.
- The owner's notes for later, nothing built: S2 verified parent or guardian access to eligible dependants; S3 telephone authorizations without a document, with visible verification status and source; S4 and S5 to be looked at again after S3 and before Phase 09; Phase 09 stays .NET MAUI.
- 30 December 2026: EC-02 S1 complete. 659 tests passed, 0 failed, 0 skipped, in two clean builds; seal test, live document test and all ten security scans passed. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.

- 30 December 2026: **EC-02 S1 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: some rules, such as a partly paid lens counting as used, are our own choice until an insurer confirms them, and one insurer administrator can start a limit again on purpose. The owner also authorized pushing it.

- 30 December 2026: CI for S1 **failed** on commit `196782e` in the browser step; the reader tests and scans after it did not run. The next run, on `4ce7a86` with the same program and tests, passed completely. The cause is unknown. A failed browser test now shows its reason on the page of the run.
- 30 December 2026: owner approved the EC-02 S2 plan, including two database migrations after a tested backup for each step, with decisions G1 to G8: S2a (visit) and S2b (parents and guardians) with a stop between them; the clinic types its own price once and no plan price is filled in; a visit is usable until 14 days after care, and each new check is recorded and shown to the patient; only the clinic sees visits; a parent or guardian must be insured with the same insurer and have an account with two-step sign-in; one insurer administrator verifies the link; a parent may appeal for the child, marked as such; Phase 09 comes after all S parts. The owner also authorized pushing the change and fix for the failed run. S2a itself needs a separate yes.
- 30 December 2026: EC-02 S2a complete. 681 tests passed in each of two clean builds, none failed or skipped; ten security scans passed; 13 deliberate faults were caught. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.

- 31 December 2026: **EC-02 S2a accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: every clinic employee sees all visits of the clinic until S4, and a clinic can ask about cover again without the birth date while a visit is open. The owner also authorized pushing it.
- 31 December 2026: CI for S2a **failed** on commit `400227a` in the browser step; the reader tests and scans after it did not run. Cause: a browser test reloaded a page before the payment request was finished. The program was right. The failure was repeated locally by slowing requests down, and the test helper was corrected. The owner authorized pushing this correction.
- 31 December 2026: the owner authorized building EC-02 S2b, parents and guardians, once CI has passed. Pushing S2b needs a separate yes.

- 31 December 2026: CI passed completely for S2a with the corrected browser test, commit `78d5b56`.

- 31 December 2026: EC-02 S2b complete. 698 tests passed, 0 failed, 0 skipped, in three clean builds; ten security scans passed; fourteen deliberate faults are caught, one of them only after a test was improved. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.

- 31 December 2026: **EC-02 S2b accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: one insurer administrator is enough to make a link, and parents see everything until the 18th birthday; teenagers' privacy and separated parents need a lawyer before real data. The owner also authorized pushing it.
- 31 December 2026: CI passed completely for S2b, commit `1ccdbbe`.

- 31 December 2026: owner approved the EC-02 S3 plan and building it, including two database migrations after a tested backup, with decisions H1 to H7: one step; made-up insurer names only; the clinic's file number and initials only; a telephone answer is checked by calling back; with one employee it stays not checked and blocks nothing; all clinic staff for now; mistakes are ended, not edited. Pushing S3 needs a separate yes.

- 31 December 2026: EC-02 S3 complete. 729 tests passed, 0 failed, 0 skipped, in two clean builds; ten security scans passed; thirteen deliberate faults are caught, one of them only after a test was improved. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.

- 31 December 2026: **EC-02 S3 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: "checked" only means that a colleague says so, and free text and files can still hold private details. The owner also authorized pushing it.
- 31 December 2026: CI passed completely for S3, commit `8225f7c`.
- 31 December 2026: the owner looked at S4 and S5 again and chose the order S4a, S4b, S5, S6.
- 31 December 2026: owner approved the S4 plan and building S4a, including two database migrations after a tested backup, with decisions J1 to J8: S4a and S4b with a stop between them; billing sees no medical reasons and no documents; two-step sign-in for the insurance desk and billing; today's clinic staff keep all three duties; a new employee starts at the front desk; administrators may give duties to themselves, recorded; taking work blocks nobody; only the insurance desk checks outside answers. D8 is decided with this. S4b and pushing S4a need their own yes.

- 31 December 2026: EC-02 S4a complete. 742 tests passed, 0 failed, 0 skipped, in two clean builds, after two earlier rounds had failures (see the report); ten security scans passed; thirteen deliberate faults are caught, two of them only after tests were added. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.

- 31 December 2026: **EC-02 S4a accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: the front desk still sees which services a patient gets, and everybody keeps all duties until an administrator changes them. The owner also authorized pushing it.
- 31 December 2026: CI for S4a **failed** on commit `b7648db` in the browser step: the claim page was 2 pixels too wide on the narrowest phone for an authorization code with wide letters. Repeated here with the widest code, and corrected.
- 31 December 2026: CI passed completely for S4a with the correction, commit `89a29d5`.
- 31 December 2026: owner approved the S4b plan and building S4b, including two database migrations after a tested backup, with decisions K1 to K8: one hour to answer, 1 to 24 possible; the clock also runs at night and on weekends; late requests up to 14 days, 2 to 30 possible; only the insurance desk notes treatment without an answer; a note is never deleted; up to five files, a safe one stays; the patient sees only that the time is over; the insurer sees one number about its answers. Pushing S4b needs its own yes.
- 31 December 2026: EC-02 S4b complete. 757 tests passed, 0 failed, 0 skipped, in two clean builds, one browser run repeated after the computer had gone to sleep; ten security scans passed; sixteen deliberate faults are caught, two of them only after tests were improved. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 31 December 2026: **EC-02 S4b accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: "urgent care" is the clinic's own word, and an approval can still be taken back after early treatment until a note or a claim draft protects it. The owner also authorized pushing it.
- 31 December 2026: CI passed completely for S4b, commit `e304aff`.
- 31 December 2026: owner approved the S5 plan and building S5, including two database migrations after a tested backup, with decisions L1 to L8: front desk and insurance desk make quotations; two-step sign-in for it, also at the front desk; a service that still needs the insurer's yes counts as paid by the patient; at most one alternative, the cheaper for the patient first; the clinic records the patient's choice, without a signature; the patient or a verified parent sees it, the insurer does not; the check of a claim is advice, and only the two existing stops remain; no quotations for outside insurers. Pushing S5 needs its own yes.
- 1 January 2027: EC-02 S5 complete. 775 tests passed, 0 failed, 0 skipped, with three complete clean builds and two small corrections on the way, see the report; ten security scans passed; fourteen deliberate faults are caught. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 1 January 2027: **EC-02 S5 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: an estimate can be too friendly while a large decision waits for a second reviewer, and it assumes that the clinic charges its full price. The owner also authorized pushing it.
- 1 January 2027: CI passed completely for S5, commit `9090519`.
- 1 January 2027: owner approved the S6 plan and building S6a, including two database migrations after a tested backup, with decisions M1 to M8: two steps, S6a and S6b; only Billing with two-step sign-in; age from the day a claim was first sent; arrived money is typed by hand and never filled in; notes are taken back, never changed; no write-offs; the last 12 months with the number of cases and no ranking; for outside insurers a note "bill sent", in S6b.
- 1 January 2027: EC-02 S6a complete. 798 tests passed, 0 failed, 0 skipped; ten security scans passed. One of fourteen deliberate faults was not noticed at first because of a weak test; after the correction all sixteen are. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 1 January 2027: **EC-02 S6a accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: nobody checks a money note a second time, and a missing amount stays in the list until money is noted for it. The owner also authorized pushing it.
- 1 January 2027: CI passed completely for S6a, commit `06936b9`.
- 1 January 2027: owner authorized building S6b as planned with S6 (M8), including two database migrations after a tested backup. Pushing needs a separate yes.
- 1 January 2027: EC-02 S6b complete. 808 tests passed, 0 failed, 0 skipped; ten security scans passed; all sixteen deliberate faults were noticed. Marked READY_FOR_REVIEW. CI: NOT RUN until pushed.
- 1 January 2027: **EC-02 S6b accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the three review items: the smaller of the bill and the named amount is expected, one bill for each outside answer, and no second check of notes and no write-offs. The owner also authorized pushing it. All S parts are complete.
- 1 January 2027: CI passed completely for S6b, commit `fb02212`.
- 1 January 2027: all documents were compared with the code at the owner's request, and outdated statements were corrected. No code changed.
- 1 January 2027: CI passed for the document update, commit `b1d9cd8`.

Next: see "Phase 09, mobile app" below.

## Phase 09, mobile app
| Step | Status | Evidence | Owner approval |
|---|---|---|---|
| Plan | ACCEPTED | [Plan and decisions](evidence/phase-09/README.md), [parity matrix](evidence/phase-09/02-mobile-feature-parity-matrix.md) | Accepted by the owner, 1 January 2027 |
| M00 Computer and phone | NOT_STARTED | — | — |
| M01 Foundation and design | NOT_STARTED | — | — |
| M02a Sign-in server | NOT_STARTED | — | — |
| M02b Sign-in in the app | NOT_STARTED | — | — |
| M03 Frame for all roles | NOT_STARTED | — | — |
| M04 Member and child | NOT_STARTED | — | — |
| M05 Cover and visits | NOT_STARTED | — | — |
| M06 Benefits and estimates | NOT_STARTED | — | — |
| M07 Authorizations and files | NOT_STARTED | — | — |
| M08 Claims of the clinic | NOT_STARTED | — | — |
| M09 Claims review and computer help | NOT_STARTED | — | — |
| M10 Settlement | NOT_STARTED | — | — |
| M11 Outside insurers | NOT_STARTED | — | — |
| M12 Clinic money | NOT_STARTED | — | — |
| M13 Insurer administration | NOT_STARTED | — | — |
| M14 Organization and platform | NOT_STARTED | — | — |
| M15 Only on a phone | NOT_STARTED | — | — |
| M16 Full check | NOT_STARTED | — | — |
| M17 Package and demonstration | NOT_STARTED | — | — |

- 1 January 2027: the owner authorized Phase 09 planning only and changed its scope: a full counterpart of the website for all roles, with .NET MAUI, Android first.
- 1 January 2027: plan prepared: 17 documents; 135 features, which cover all 37 pages and 184 API addresses. No code, installation or database change.
- 1 January 2027: **Phase 09 plan accepted by Dr. Anthony Anyanwu** in the Claude Code session, with the decisions N1 to N12 as recommended. The owner also authorized writing the proposed changes into the project files. Installing, building and pushing are not authorized.

Next: the owner authorizes planning of M00.

## Status vocabulary
NOT_STARTED, IN_PROGRESS, BLOCKED, READY_FOR_REVIEW, ACCEPTED. Claude must never mark ACCEPTED without explicit owner approval. Record changes and date, actual commands/results, skipped checks, security findings, decisions and remaining tasks, with sanitized evidence paths. If a gate is incomplete mark BLOCKED or READY_FOR_REVIEW.
## Phase 00 summary
All entries are dated 28 December 2026. The complete history is kept locally in `evidence/phase-00/`, which is not committed because it describes the owner's computer.

1. First readiness check: BLOCKED. A supported OS, the .NET 10 SDK and a verified backup were missing.
2. Verified backups made; project moved to Ubuntu on WSL 2 with matching hashes; ADR-010 approved.
3. Owner approved the revised exit gate, G1 to G12 and A1 to A4.
4. Owner installed the tools and made a tested, encrypted off-device backup.
5. Final check: G1 to G12 and A1 to A4 PASS. **Accepted by Dr. Anthony Anyanwu.**

## Phase 01 log
- 28 December 2026: planning authorized, then implementation authorized with decisions D1 to D7. ADRs 001, 002, 003, 006, 008, 009, 011, 012 and 013 approved; 004, 005 and 007 deferred to their phases.
- Owner's added requirements: a database outage must fail readiness without crashing the API, while missing required configuration must be reported separately; vulnerability checks must enforce the gate; no remote repository without separate authorization.
- 28 December 2026: owner assigned dedicated ports: web 3071, API 8071, Python service 8072 (reserved), PostgreSQL 5433. Checked in Ubuntu and Windows. See ADR-014.
- 28 December 2026: implementation complete. 97 tests passed, 0 failed, 0 skipped, in two clean builds; all local security scans passed. CI on GitHub: NOT RUN (no remote repository). Marked READY_FOR_REVIEW.

- 28 December 2026: **Phase 01 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the three review items: the `gosu` exceptions (expire 31 March 2027), the PostgreSQL image findings without a Debian fix, and the unsupported ESLint 9.

Carried into Phase 02: HTTPS before sign-in (TR-12), sign-in key storage (TR-14), rate limiting (TR-11), database owner and migration roles with row-level security (TR-06), and a recheck of the database image and ESLint. CI on GitHub is still NOT RUN.

Next: the owner authorizes Phase 02 planning. Implementation needs a separate approval after that.

## Phase 02 log
- 28 December 2026: owner approved the plan and authorized implementation, with these decisions: invitations are written to a private local file (no email service); two-step sign-in is required for platform, provider and insurer administrators, reviewers, settlement officers and auditors; sessions end after 30 minutes idle or 8 hours; HTTPS is used locally with a certificate the owner approves in Windows; simple sign-in pages are built now and polished screens stay in Phase 06.
- 28 December 2026: implementation complete. 151 tests passed, 0 failed, 0 skipped, in two clean builds; all local security scans passed. Marked READY_FOR_REVIEW. Known gaps: no password or phone reset (TR-21); signed-in pages not yet clicked through in a real browser; CI on GitHub NOT RUN.

- 28 December 2026: **Phase 02 accepted by Dr. Anthony Anyanwu** in the Claude Code session. The owner also created a GitHub repository and authorized pushing this project to it.

- 28 December 2026: the owner was told the GitHub repository is public and chose to keep it public for now. The pre-upload review (A3) was repeated on the full history: no secrets, private reports or details of other projects found. The review must be repeated before later pushes.

Carried forward: password and lost-phone reset (TR-21), leaked-password checks (TR-02), and a click-through of the signed-in pages in a real browser.

Next: the owner authorizes Phase 03 planning.

## Phase 03 log
- 28 December 2026: the owner pushed the project to GitHub. The first CI run there passed the build and all tests.
- 28 December 2026: owner approved the plan and authorized implementation, with these decisions: a clinic enters member number and date of birth; it sees only the outcome, plan name and member's share; an answer is valid for 24 hours; administrators can reset sign-in for their own staff.
- 28 December 2026: implementation complete. 182 tests passed, 0 failed, 0 skipped, in two clean builds; all local security scans passed. Marked READY_FOR_REVIEW. CI for this phase: NOT RUN until pushed.

- 28 December 2026: the owner reported a development warning caused by a browser extension; fixed in commit `0d11737`.
- 28 December 2026: **Phase 03 accepted by Dr. Anthony Anyanwu** in the Claude Code session.

Carried into Phase 04: check yearly limits against claims; decide who may file an appeal (docs/03 and docs/08 differ); buttons for ending contracts and enrollments. Still open: sign-in reset for an only administrator (TR-21) and leaked-password checks (TR-02).

Next: the owner authorizes Phase 04 planning.

## Phase 04 log
- 28 December 2026: owner approved the plan and authorized implementation, with these decisions: ClamAV scans uploads and runs only when needed; PDF, JPG and PNG up to 10 MB each and 10 per claim; the clinic or the member may appeal, never the reviewer; a different reviewer decides an appeal; documents are kept encrypted outside the project.
- 28 December 2026: the owner asked that Claude push to GitHub itself after asking each time. A key limited to this repository is used.
- 29 December 2026: implementation complete. 225 tests passed, 0 failed, 0 skipped, in two clean builds; all local security scans passed. Marked READY_FOR_REVIEW. CI for this phase: NOT RUN until pushed.

- 29 December 2026: **Phase 04 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: the ClamAV image findings without a fix, and approval by a single reviewer.

Carried into Phase 05: decide on a second approval for large claims (TR-30). Carried into Phase 06: appeals by members. Still open: sign-in reset for an only administrator (TR-21) and leaked-password checks (TR-02).

Next: the owner authorizes Phase 05 planning.

## Phase 05 log
- 29 December 2026: owner approved the plan and authorized implementation, with these decisions: two reviewers when the insurer would pay more than NGN 250,000, adjustable; two different settlement officers for every payment and every reversal; a partly approved claim is payable when the clinic accepts it or after 14 days without an appeal; no appeal after payment starts.
- 29 December 2026: backend, pages, demo officers and documents built. Two weaknesses found and fixed on the way: earlier reviewers could block an appeal decision, and long waits behind other people ended in an unexpected error.
- 29 December 2026: work finished and ready for review. Evidence: evidence/phase-05/verification-report.md and learning-notes.md.
- 29 December 2026: **Phase 05 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: the administrator alone can change the second-approval amount, and an appeal of a large claim can need four reviewers.

Carried into Phase 06: appeals by members. Still open: TR-35 (second-approval amount), TR-21 (sign-in reset for an only administrator) and TR-02 (leaked-password checks).

Next: the owner authorizes Phase 06 planning.

## Phase 06 log
- 29 December 2026: owner approved the plan and authorized implementation, with these decisions: members see coverage, services, amounts, decisions with reasons and payment status, but no documents, reviewer names or internal steps; members may appeal until a payment is prepared, even after the clinic accepts; members must use two-step sign-in; no emergency access to private data for the platform operator; old and new values recorded when the second-approval amount changes; the platform operator may start a sign-in reset for an organization's only administrator; leaked-password checks wait; Playwright and axe are allowed as test tools.
- 29 December 2026: implementation complete. 281 tests passed, 0 failed, 0 skipped, in two clean builds; all local security scans passed. Marked READY_FOR_REVIEW. CI for this phase: NOT RUN until pushed.
- 29 December 2026: **Phase 06 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: members cannot be reset after losing every sign-in method, and a mistyped email could invite the wrong person. Both must be solved before real people use the system.

Still open: the two items above, TR-35 (second-approval amount), TR-02 (leaked-password checks), and response times (NFR-04) not measured.

Next: the owner authorizes Phase 07 planning.

## Phase 07 log
- 29 December 2026: owner approved the plan and authorized implementation, with these decisions: only the insurer's reviewers and auditors see hints; they are called "Worth a closer look", never "fraud"; a strong hint needs a short note and "useful" or "not useful" before deciding; the learned score is shown only if it beats the clear rules on unseen pretend claims; printed English documents up to 50 pages; 30 demo claims in a separate fictional insurer; new free tools with locked versions and checked licences.
- 29 December 2026: implementation complete. 369 tests passed, 0 failed, 0 skipped, in two clean builds; seal test, live document test and all local security scans passed. The first model evaluation was discarded and repeated under a stricter bar. Marked READY_FOR_REVIEW. CI for this phase: NOT RUN until pushed.
- 29 December 2026: **Phase 07 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: hints will sometimes be wrong, and performance on real claims is unknown.

Still open: the Phase 06 items on member sign-in and mistyped invitations, TR-35 (second-approval amount), TR-02 (leaked-password checks), and response times (NFR-04) not measured. Hidden orders in documents (TR-47) must be tested again in Phase 08.

Next: the owner authorizes Phase 08 planning.

## Phase 08 log
- 29 December 2026: owner approved the plan and authorized implementation, with these decisions: a summary is made only when a reviewer asks; reviewers get summaries and auditors may read them; only codes, amounts, relative days, rule results and hints may leave the computer; administrators and auditors ask questions about their own organization's totals; Microsoft's framework only if its trial passes; only AI companies that do not keep the data.
- Change by the owner with the approval: cheap, good paid models with routing by difficulty, instead of free models only. The owner's OpenRouter balance is small and shared with other projects, so hard money limits apply. The live test, and with it any spending, still needs a separate approval after everything is built.
- 29 December 2026: the owner approved two live tests with 25 and 10 made-up claims. Real cost about 1.3 US cents.
- 29 December 2026: implementation complete. 470 tests passed, 0 failed, 0 skipped, in two clean builds; all local security scans passed. Marked READY_FOR_REVIEW. CI for this phase: NOT RUN until pushed.
- 29 December 2026: **Phase 08 accepted by Dr. Anthony Anyanwu** in the Claude Code session, including the two review items: with language models switched on, plan codes, amounts and rule results leave the computer; and the check proves sources and numbers, not good judgement. A legal review is needed before real patient data is ever used.

Still open: the corrected summaries and the question model are not measured live; the Phase 06 items on member sign-in and mistyped invitations; TR-35, TR-02 and TR-57; response times (NFR-04) not measured.

- 29 December 2026: Phase 08 was pushed, and GitHub's checks passed on commit `83ce008`. The runs for Phases 04 to 07 passed as well after each push.
- 29 December 2026: at the owner's request, README.md and IMPLEMENTATION.md were rewritten with the full description, history, mistakes and fixes, and outdated documents were brought in line with the code. No program code changed.
- 29 December 2026: correction. The reports of Phases 05 to 08 named one security scan too many, because an extra PASS line was counted. The right numbers are nine for Phases 05 and 06 and ten for Phases 07 and 08. No scan was missing. All ten passed again today.

Next: the owner authorizes Phase 09 planning.
