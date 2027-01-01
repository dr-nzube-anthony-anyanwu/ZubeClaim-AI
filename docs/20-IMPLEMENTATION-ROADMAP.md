# Implementation roadmap (source of truth)

Version 1.0 | Sequential phase gates. Each phase may span multiple sessions. No phase is automatically approved. Read CLAUDE.md, this file and CLAUDE-CODE-PROMPTS.md every session.

## Protocol
Before work: read status, prerequisites and listed documents; inventory current repo and uncommitted changes; propose a small plan and tests. Work only within the authorized phase. Update PHASE-STATUS.md after actual implementation and evidence. Stop at phase boundary for owner review. If a gate fails or tools unavailable, mark BLOCKED; do not hide failure or advance. Decisions outside scope need an ADR and owner approval. Security gates apply in every phase, not only phase 10. Local ports are fixed by ADR-014: web 3071, API 8071, Python service 8072 (Phase 07), PostgreSQL 5433.

## Phase 00 — Environment readiness
**Read:** 06-TECH-STACK, 09-SECURITY-ARCHITECTURE, 19-DEPLOYMENT (in docs/, add .md).

**Scope:** Inspect OS support, SSD and disk, existing tool versions; propose supported install commands and repo location. Ask before installing or modifying OS, drives or credentials. No app code. Record local setup and version choices.

**Verification:** dotnet --info; node --version; python3 --version; git --version; optional docker version. Record actual commands and output summaries.

**Exit gate (revised; approved by owner 28 December 2026).** All must pass. Status: accepted 28 December 2026; detailed evidence is kept locally.
- G1 Supported OS: Ubuntu version is on Microsoft's .NET 10 list.
- G2 Workspace is in the Ubuntu file system and matched its verified backup when copied.
- G3 Local backup verified by test extraction and hashes.
- G4 Second backup kept off the laptop and test-opened.
- G5 At least 20 GB free on C: after installs.
- G6 .NET 10 SDK, Node 24, Git and Gitleaks run in Ubuntu.
- G7 A temporary .NET project builds and runs outside the repository.
- G8 Docker works from Ubuntu and existing resources are preserved.
- G9 VS Code and Claude Code open the Ubuntu workspace.
- G10 Package sources are reachable from Ubuntu.
- G11 Secure configuration: no secrets in the project; no use of AWS or Azure credentials.
- G12 Project ports are free.

Additional owner requirements:
- A1 The Windows host continues to receive appropriate security updates.
- A2 Secret scans use redacted output.
- A3 Diagnostic and evidence documents are reviewed for sensitive information before any GitHub upload.
- A4 All existing project data, credentials and Docker resources are preserved.

Recovery of the external SSD (D:) is a separate workstream and not part of this gate.

**Dependency:** Owner approval to start.

## Phase 01 — Repository and secure foundation
**Read:** 05-SYSTEM-ARCHITECTURE, 06-TECH-STACK, 09-SECURITY-ARCHITECTURE, 10-THREAT-MODEL, 12-DEVSECOPS, 18-TESTING-STRATEGY (in docs/, add .md).

**Scope:** Scaffold .NET solution (Api, Application, Domain, Infrastructure, Tests), Next.js shell, test layout, secure config, .gitignore, health endpoints, ProblemDetails, logging/redaction, CI secret/dependency scans, local DB profile. Create first ADR, baseline threat register. No business features yet.

**Verification:** dotnet restore/build/test; npm ci/lint/typecheck/build; gitleaks; dependency scans. Record actual commands and output summaries.

**Exit gate:** Repeatable local build, anonymous protected test endpoint denied, secure config/secret scan, health observed, all docs synced.

**Dependency:** Phase 00 accepted by owner.

## Phase 02 — Identity, organizations and tenant isolation
**Read:** 03-USER-ROLES, 07-DATABASE-DESIGN, 08-API-SPECIFICATION, 09-SECURITY-ARCHITECTURE, 11-DATA-PRIVACY, 18-TESTING-STRATEGY (in docs/, add .md).

**Scope:** Implement ASP.NET Identity, invitation, verified org membership, role policies, privileged MFA and session revocation, resource-based checks, DB role separation and RLS. Add fake organizations and role fixtures. Test browser same-origin cookie + CSRF. Do not implement custom mobile JWT.

**Verification:** dotnet test including real Postgres integration; auth/CSRF rate-limit and tenant tests. Record actual commands and output summaries.

**Exit gate:** FR-01/02; two providers/insurers and member isolation including pooled DB context; no self-promotion, no global admin raw data access.

**Dependency:** Phase 01 accepted by owner.

## Phase 03 — Insurance catalog, contracts and eligibility
**Read:** 02-PRD, 03-USER-ROLES, 04-CLAIMS-LIFECYCLE, 07-DATABASE-DESIGN, 08-API-SPECIFICATION (in docs/, add .md).

**Scope:** Implement insurer plans/published versions, tariffs, benefit rules, provider network contracts, synthetic enrollments and eligibility checks using service date. Create versioned deterministic rule evaluator and seed fixtures. Minimize eligible response.

**Verification:** dotnet test; migration rehearsal; contract and date boundary tests. Record actual commands and output summaries.

**Exit gate:** FR-03/04/05; expired and unmatched coverage fail/unknown; authorized access scoped; published versions immutable.

**Dependency:** Phase 02 accepted by owner.

## Phase 04 — Claims workflow and document security
**Read:** 04-CLAIMS-LIFECYCLE, 07-DATABASE-DESIGN, 08-API-SPECIFICATION, 09-SECURITY-ARCHITECTURE, 10-THREAT-MODEL, 18-TESTING-STRATEGY (in docs/, add .md).

**Scope:** Implement draft, item totals, quarantine upload/scan/download, immutable submission and idempotency, insurer review queue, information request, resubmission, decisions, appeals and audit. Add concurrency-safe benefit reservations and document safe handling; no AI dependency.

**Verification:** dotnet test; upload and object-access tests; concurrent submit/approval tests. Record actual commands and output summaries.

**Exit gate:** FR-06/07/08/10; invalid transitions blocked, decimal amounts reconcile, scanner failure denies download, claim revisions preserved.

**Dependency:** Phase 03 accepted by owner.

## Phase 05 — Simulated settlement and reconciliation
**Read:** 03-USER-ROLES, 04-CLAIMS-LIFECYCLE, 07-DATABASE-DESIGN, 08-API-SPECIFICATION, 10-THREAT-MODEL (in docs/, add .md).

**Scope:** Implement separate preparation and authorization, simulated payment reference, append-only ledger, retry reconciliation and reversal. Add transaction and unique idempotency constraints, audit. Never add real payment provider.

**Verification:** dotnet test; duplicate/replay/concurrent settlement and ledger reconciliation tests. Record actual commands and output summaries.

**Exit gate:** FR-09; reviewer cannot self-authorize, no duplicate payment, no real funds; ledger balances and audit verified.

**Dependency:** Phase 04 accepted by owner.

## Phase 06 — Web portals and complete manual workflow
**Read:** 02-PRD, 03-USER-ROLES, 08-API-SPECIFICATION, 17-UI-UX-DESIGN, 18-TESTING-STRATEGY (in docs/, add .md).

**Scope:** Build original Next.js responsive landing, login, provider, insurer, member and command screens. Connect actual API with typed client, safe cookie proxy/same origin and CSRF, real loading/error states. Add role-scoped dashboards and E2E using synthetic accounts.

**Verification:** npm lint/typecheck/build; Playwright end-to-end; dotnet test. Record actual commands and output summaries.

**Exit gate:** FR-13 basic dashboards/14/15; one end-to-end manual scenario works, unauthorized navigation and API denied; no mock UI presented as live.

**Dependency:** Phase 05 accepted by owner.

## Phase 07 — Document intelligence and fraud-risk ML
**Read:** 13-AGENTIC-AI-ARCHITECTURE, 14-FRAUD-RISK-ENGINE, 15-AI-EVALUATION, 16-SYNTHETIC-DATA (in docs/, add .md).

**Scope:** Generate deterministic dataset and synthetic PDFs, build sandboxed Tesseract/pypdf extraction, scoped internal Python FastAPI scoring, rules baseline and model experiment. Use versioned model artifacts, explain flags, add metrics and local test adapter. Keep manual review usable.

**Verification:** pytest; schema/contract tests; reproducible training/eval command; .NET integration tests. Record actual commands and output summaries.

**Exit gate:** FR-11 extraction/12; held-out synthetic results documented, no fabricated evidence or real PII, no AI decisions.

**Dependency:** Phase 06 accepted by owner.

## Phase 08 — Agentic orchestration and analytics
**Read:** 09-SECURITY-ARCHITECTURE, 13-AGENTIC-AI-ARCHITECTURE, 15-AI-EVALUATION (in docs/, add .md).

**Scope:** Verify SDK docs and make small OpenRouter-compatible adapter proof using fake model first; build explicit workflow for eight agents, durable outbox/jobs, allowlisted tools, budget/time/call limits, failure handling, safe analytics query registry, evidence UI and redacted traces. Live calls only with owner approval and synthetic data.

**Verification:** dotnet test; pytest; prompt-injection/tenant/budget/failure tests; held-out evaluation. Record actual commands and output summaries.

**Exit gate:** FR-11/12/13; no agent can approve/pay, invalid evidence rejected, manual path works on outage, costs and metrics reported honestly.

**Dependency:** Phase 07 accepted by owner.

## Eye care upgrade (between Phase 08 and Phase 09)
Added by the owner on 29 December 2026 (ADR-031), in five parts with their own approvals: UX-01 design, UX-02 requests for access, EC-01a benefits, EC-01b benefits before care, EC-01c authorization. **Status:** all five accepted on 29 and 30 December 2026. Evidence: `evidence/ux-01` to `evidence/ec-01c`.

## EC-02 product expansion (between the eye care upgrade and Phase 09)
Plan accepted by the owner on 30 December 2026. Each part had its own approval to plan, build and accept. **Status:** all parts accepted, the last one on 1 January 2027. Criteria: `evidence/ec-02/09-acceptance-criteria.md`.
- **S1** Honest optical limits. **Dependency:** none. Built on 30 December 2026; see PHASE-STATUS.md.
- **S2a** One visit, and several authorizations for one claim. **Dependency:** S1 accepted by owner. Built on 30 December 2026; see PHASE-STATUS.md.
- **S2b** Verified parent or guardian access to eligible dependants. **Dependency:** S2a accepted by owner. Built on 31 December 2026; see PHASE-STATUS.md.
- **S3** Insurers outside ZubeClaim. **Dependency:** S2b accepted by owner. Built on 31 December 2026; see PHASE-STATUS.md. Owner's note: a telephone authorization may be recorded without a document, but its verification status and where it came from must always be visible.
- **S4a** Duties and one list of work. **Dependency:** S3 accepted by owner. Built on 31 December 2026; see PHASE-STATUS.md.
- **S4b** Waiting times, "treated without answer", files on requests, withdrawing unused approvals. **Dependency:** S4a accepted by owner. Built on 31 December 2026; see PHASE-STATUS.md.
- **S5** Cost estimates and "Is this claim complete?". **Dependency:** S4b accepted by owner. Built on 31 December 2026; see PHASE-STATUS.md.
- **S6a** Money for clinics: unpaid claims by age, what arrived, differences, reasons and answer times. **Dependency:** S5 accepted by owner. Built on 1 January 2027; see PHASE-STATUS.md.
- **S6b** the same for outside insurers, with the clinic's note "bill sent". **Dependency:** S6a accepted by owner. Built on 1 January 2027; see PHASE-STATUS.md. The owner decided on 30 December 2026 that all S parts come before Phase 09, and on 31 December 2026 on the order S4a, S4b, S5, S6.
- **Phase 09** stays an Android app with .NET MAUI.

## Phase 09 — Android mobile client
**Read:** `evidence/phase-09/`, which replaces the blueprint's text for this phase, and 03, 06, 08, 09, 17 in docs/.

**Scope:** every function of the website for all roles, as a .NET MAUI app for Android, in eight stages with the parts M00 to M17 (`evidence/phase-09/11-implementation-roadmap.md`). Standard sign-in with Authorization Code and PKCE, no homemade tokens, no WebView, no stored records. Plan accepted on 1 January 2027; each stage needs its own approvals.

**Verification:** `evidence/phase-09/12-testing-and-acceptance-criteria.md`. Record actual commands and output summaries.

**Exit gate:** FR-16; every line of the parity matrix is verified, or the owner has approved leaving it out; real API success, unauthorized access denied, sign-out clears sensitive state; report what was not verified on a real phone.

**Dependency:** Phase 08 and all EC-02 parts accepted by owner. Met on 1 January 2027.

## Phase 10 — Release hardening and portfolio evidence
**Read:** 09-SECURITY-ARCHITECTURE, 10-THREAT-MODEL, 11-DATA-PRIVACY, 12-DEVSECOPS, 15-AI-EVALUATION, 18-TESTING-STRATEGY, 19-DEPLOYMENT (in docs/, add .md).

**Scope:** Run complete suites and vulnerability reviews, test backup/restore, audit events, accessibility, performance and AI eval. Prepare reproducible seed and showcase script, architecture diagram and honest case study. If user approves, deploy synthetic-only demo to permitted hosting after verifying quotas and persistence; otherwise record locally.

**Verification:** full test matrix; ZAP baseline authorized staging; Gitleaks/Trivy/Semgrep; restore drill; smoke tests. Record actual commands and output summaries.

**Exit gate:** All P0 gates satisfied; unresolved critical/high exploitable findings block release; signed owner decision on remaining risks; no live data, no real payment, no claims of compliance.

**Dependency:** Phase 09 accepted by owner.
