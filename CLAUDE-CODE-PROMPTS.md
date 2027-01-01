# Claude Code phase prompts

Paste only the prompt for the approved phase. The permanent CLAUDE.md instructions still apply. Read the current status before any work.

Local ports for every phase (ADR-014): web 3071, API 8071, Python service 8072, virus scanner 8073, PostgreSQL 5433, on 127.0.0.1 only.

## Working through a phase
The owner sends one of these at each step. Each is a separate approval.

| Step | Prompt |
|---|---|
| Resume | Read CLAUDE.md, the live phase status, Git changes, relevant documents and the current phase prompt. Summarize what is done, outstanding tests and blockers. Resume only authorized work. |
| Plan | Prepare the detailed plan for Phase NN: files, test matrix, security controls, dependencies, ADR decisions, storage and cost impact, and prerequisites. Do not edit until approved. |
| Implement | I approve the Phase NN plan and authorize implementation within that scope. Run real tests, mark READY_FOR_REVIEW only when all required criteria pass, then stop. |
| Accept | I reviewed the Phase NN evidence and accept Phase NN. Record my acceptance and the date. Do not begin another phase. |

## Phase 00 — Environment readiness

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 00: Environment readiness. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 06-TECH-STACK, 09-SECURITY-ARCHITECTURE, 19-DEPLOYMENT. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Inspect OS support, SSD and disk, existing tool versions; propose supported install commands and repo location. Ask before installing or modifying OS, drives or credentials. No app code. Record local setup and version choices.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet --info; node --version; python --version; git --version; optional docker version. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: The revised exit gate approved on 28 December 2026 (G1 to G12 and A1 to A4) in docs/20-IMPLEMENTATION-ROADMAP.md.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-00/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 01 — Repository and secure foundation

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 01: Repository and secure foundation. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 05-SYSTEM-ARCHITECTURE, 06-TECH-STACK, 09-SECURITY-ARCHITECTURE, 10-THREAT-MODEL, 12-DEVSECOPS, 18-TESTING-STRATEGY. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Scaffold .NET solution (Api, Application, Domain, Infrastructure, Tests), Next.js shell, test layout, secure config, .gitignore, health endpoints, ProblemDetails, logging/redaction, CI secret/dependency scans, local DB profile. Create first ADR, baseline threat register. No business features yet.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet restore/build/test; npm ci/lint/typecheck/build; gitleaks; dependency scans. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: Repeatable local build, anonymous protected test endpoint denied, secure config/secret scan, health observed, all docs synced.

Slices, in order: Import foundation; lock tools; API closed auth/health; real dedicated DB readiness; frontend; CI & local scanners.

Evidence the owner reviews: Builds; 401; 200/503 health; sanitized logs; dependency/SAST/secret scans; unchanged other containers.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-01/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 02 — Identity, organizations and tenant isolation

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 02: Identity, organizations and tenant isolation. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 03-USER-ROLES, 07-DATABASE-DESIGN, 08-API-SPECIFICATION, 09-SECURITY-ARCHITECTURE, 11-DATA-PRIVACY, 18-TESTING-STRATEGY. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Implement ASP.NET Identity, invitation, verified org membership, role policies, privileged MFA and session revocation, resource-based checks, DB role separation and RLS. Add fake organizations and role fixtures. Test browser same-origin cookie + CSRF. Do not implement custom mobile JWT.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet test including real Postgres integration; auth/CSRF rate-limit and tenant tests. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-01/02; two providers/insurers and member isolation including pooled DB context; no self-promotion, no global admin raw data access.

Slices, in order: Identity + invitation; MFA/session revocation; memberships/roles; enforce tenant access & DB RLS; same-origin cookies/CSRF.

Evidence the owner reviews: Cross-tenant denied; role escalation denied; CSRF fail; connection-pool context reset; provisioned test identities only.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-02/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 03 — Insurance catalog, contracts and eligibility

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 03: Insurance catalog, contracts and eligibility. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 02-PRD, 03-USER-ROLES, 04-CLAIMS-LIFECYCLE, 07-DATABASE-DESIGN, 08-API-SPECIFICATION. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Implement insurer plans/published versions, tariffs, benefit rules, provider network contracts, synthetic enrollments and eligibility checks using service date. Create versioned deterministic rule evaluator and seed fixtures. Minimize eligible response.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet test; migration rehearsal; contract and date boundary tests. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-03/04/05; expired and unmatched coverage fail/unknown; authorized access scoped; published versions immutable.

Slices, in order: Plans/versioning; tariffs/benefit determinism; provider network; enrollment/eligibility.

Evidence the owner reviews: Date boundary & immutable versions; scoped responses; no fake eligibility.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-03/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 04 — Claims workflow and document security

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 04: Claims workflow and document security. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 04-CLAIMS-LIFECYCLE, 07-DATABASE-DESIGN, 08-API-SPECIFICATION, 09-SECURITY-ARCHITECTURE, 10-THREAT-MODEL, 18-TESTING-STRATEGY. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Implement draft, item totals, quarantine upload/scan/download, immutable submission and idempotency, insurer review queue, information request, resubmission, decisions, appeals and audit. Add concurrency-safe benefit reservations and document safe handling; no AI dependency.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet test; upload and object-access tests; concurrent submit/approval tests. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-06/07/08/10; invalid transitions blocked, decimal amounts reconcile, scanner failure denies download, claim revisions preserved.

Slices, in order: Draft/line items; private quarantine/scanning; submit immutable revisions; reviewer queue/appeals.

Evidence the owner reviews: Invalid transitions, authorization on documents, concurrency/idempotency, failed scanner blocks.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-04/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 05 — Simulated settlement and reconciliation

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 05: Simulated settlement and reconciliation. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 03-USER-ROLES, 04-CLAIMS-LIFECYCLE, 07-DATABASE-DESIGN, 08-API-SPECIFICATION, 10-THREAT-MODEL. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Implement separate preparation and authorization, simulated payment reference, append-only ledger, retry reconciliation and reversal. Add transaction and unique idempotency constraints, audit. Never add real payment provider.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet test; duplicate/replay/concurrent settlement and ledger reconciliation tests. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-09; reviewer cannot self-authorize, no duplicate payment, no real funds; ledger balances and audit verified.

Slices, in order: Simulated settlement state machine; separation of duties; ledger/reconciliation/reversal.

Evidence the owner reviews: Double-pay/replay prevention; balanced ledger; no actual money integration.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-05/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 06 — Web portals and complete manual workflow

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 06: Web portals and complete manual workflow. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 02-PRD, 03-USER-ROLES, 08-API-SPECIFICATION, 17-UI-UX-DESIGN, 18-TESTING-STRATEGY. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Build original Next.js responsive landing, login, provider, insurer, member and command screens. Connect actual API with typed client, safe cookie proxy/same origin and CSRF, real loading/error states. Add role-scoped dashboards and E2E using synthetic accounts.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: npm lint/typecheck/build; Playwright end-to-end; dotnet test. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-13 basic dashboards/14/15; one end-to-end manual scenario works, unauthorized navigation and API denied; no mock UI presented as live.

Slices, in order: Original public landing; provider/insurer/member/admin portals; API types and same-origin proxy; accessible responsive flows.

Evidence the owner reviews: Real E2E workflow; negative route/API access; contrast/keyboard/mobile; no fake metrics.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-06/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 07 — Document intelligence and fraud-risk ML

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 07: Document intelligence and fraud-risk ML. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 13-AGENTIC-AI-ARCHITECTURE, 14-FRAUD-RISK-ENGINE, 15-AI-EVALUATION, 16-SYNTHETIC-DATA. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Generate deterministic dataset and synthetic PDFs, build sandboxed Tesseract/pypdf extraction, scoped internal Python FastAPI scoring, rules baseline and model experiment. Use versioned model artifacts, explain flags, add metrics and local test adapter. Keep manual review usable.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: pytest; schema/contract tests; reproducible training/eval command; .NET integration tests. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-11 extraction/12; held-out synthetic results documented, no fabricated evidence or real PII, no AI decisions.

Slices, in order: Synthetic dataset & generated docs; sandbox OCR; scoped model/rules; evaluation.

Evidence the owner reviews: Reproducible held-out metrics with limitations; no real patient data; model never decides.

Port: the internal FastAPI service listens on 127.0.0.1:8072 and accepts only authenticated calls from the .NET worker. Its address comes from configuration, not code.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-07/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 08 — Agentic orchestration and analytics

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 08: Agentic orchestration and analytics. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 09-SECURITY-ARCHITECTURE, 13-AGENTIC-AI-ARCHITECTURE, 15-AI-EVALUATION. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Verify SDK docs and make small OpenRouter-compatible adapter proof using fake model first; build explicit workflow for eight agents, durable outbox/jobs, allowlisted tools, budget/time/call limits, failure handling, safe analytics query registry, evidence UI and redacted traces. Live calls only with owner approval and synthetic data.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet test; pytest; prompt-injection/tenant/budget/failure tests; held-out evaluation. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-11/12/13; no agent can approve/pay, invalid evidence rejected, manual path works on outage, costs and metrics reported honestly.

Slices, in order: Explicit agent workflow; provider adapter; fake-model test then approved OpenRouter; budgeted tools/jobs; evidence UI.

Evidence the owner reviews: Injection/tenant/budget/timeout tests; no AI approval or payment; manual fallback.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-08/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## EC-02 — Product expansion (before Phase 09)

**All parts are built and accepted (1 January 2027).** The prompts below are kept as a record. Plan accepted 30 December 2026; one prompt was used at a time. Prompts for the optional parts S4 to S6 are in `evidence/ec-02/11-claude-code-prompts.md`.

### Common rules (part of every prompt)
```text
Read CLAUDE.md, IMPLEMENTATION.md sections 2, 3, 10 and 11, PHASE-STATUS.md and evidence/ec-02/.
Check the code before you believe a document. Plan only: no edits, no migrations, no packages, no push.
Preserve accepted phases, the design system, tenant separation, RLS, two-step sign-in and the rule that people decide.
Made-up data and pretend money only. Never use a real HMO's name in example data.
Include fictional examples for testing and demonstrations, with steps in START-HERE.md.
Present: what changes for people, gaps, threats with a test that must fail safely, files, two migrations after a backup
restored as a test, checks, decisions with your recommendation, limits, going back. Plain English, short tables.
Stop and wait for my approval. After building: two clean builds, all tests, ten scans, live test, deliberate faults,
report and learning notes, READY_FOR_REVIEW, then stop. Never accept your own work.
```

### S1 – Honest optical limits
```text
I authorize planning of EC-02 S1 only: nested limits, money per number of months, one pair counted once, and the eye
on claim and request lines. Use evidence/ec-02/09, part S1, and draft ADR-036. Threats TR-81 to TR-83.
Every existing plan must calculate exactly as before; prove it. Plan an independent calculation, and a race between
two different clinics. Assume the same price for every clinic (decision D3). Follow the common rules.
```

### S2 – One visit
```text
I authorize planning of EC-02 S2 only: an insurance visit that connects check, authorizations and claim, services taken
over instead of typed again, several authorizations for one claim, verified parent or guardian access to eligible
dependants under 18, linked by the insurer, and an optional referral note. Drafts ADR-037 and 038, threats TR-84 to TR-86. Show how existing links move without loss.
No medical notes and no prescription values. A claim without a visit must still work. Follow the common rules.
```

### S3 – Insurers outside ZubeClaim
```text
I authorize planning of EC-02 S3 only: clinics record outside insurers and their approvals with person, time, way and
proof; a second person compares; one list for all work. A telephone authorization may be recorded without a document,
but its verification status and where it came from must always be visible. Draft ADR-039, threats TR-87 to TR-89. ZubeClaim must never call
such a record approved, and the database must refuse any link to decisions, payments or the ledger. No connection to a
real insurer. Follow the common rules.
```

## Phase 09 — Android mobile client

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 09: Android mobile client. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 03-USER-ROLES, 06-TECH-STACK, 08-API-SPECIFICATION, 09-SECURITY-ARCHITECTURE, 17-UI-UX-DESIGN. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Verify MAUI SDK and Android setup on supported OS; choose approved OIDC provider with Authorization Code + PKCE, no homemade tokens. Implement member coverage and claim status; optionally provider draft/upload if gated. Native OS secure storage, no plaintext sensitive cache. Use physical phone over trusted local debug workflow, scrcpy for demo. If auth not ready, stop and propose options.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: dotnet build Android target; mobile auth/role tests; physical-device smoke test. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: FR-16; real API success, unauthorized access denied, logout clears sensitive state; report if device build not verified.

Slices, in order: MAUI Android; supported OIDC+PKCE; member status and coverage; secure storage.

Evidence the owner reviews: Real Android build/test, logout and access isolation; no homemade JWT.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-09/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```

## Phase 10 — Release hardening and portfolio evidence

```text
You are the implementation engineer for ZubeClaim AI. Implement ONLY Phase 10: Release hardening and portfolio evidence. Read CLAUDE.md, AGENTS.md, README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and these docs: 09-SECURITY-ARCHITECTURE, 10-THREAT-MODEL, 11-DATA-PRIVACY, 12-DEVSECOPS, 15-AI-EVALUATION, 18-TESTING-STRATEGY, 19-DEPLOYMENT. Verify paths and versions. If the prerequisite is not accepted, stop and explain. Inspect git status and preserve existing changes. Present a concise plan with files and test cases before edits.

Scope: Run complete suites and vulnerability reviews, test backup/restore, audit events, accessibility, performance and AI eval. Prepare reproducible seed and showcase script, architecture diagram and honest case study. If user approves, deploy synthetic-only demo to permitted hosting after verifying quotas and persistence; otherwise record locally.

Security: comply with docs/09-SECURITY-ARCHITECTURE.md and docs/10-THREAT-MODEL.md; never use real patient data, real payment rails, exposed secrets or unapproved paid resources; never weaken controls to make tests pass. For new endpoints implement resource/tenant authorization and negative tests. Do not make unrelated changes.

Verification: full test matrix; ZAP baseline authorized staging; Gitleaks/Trivy/Semgrep; restore drill; smoke tests. Use actual available commands; report failures, skipped tests and unverified assumptions.

Acceptance: All P0 gates satisfied; unresolved critical/high exploitable findings block release; signed owner decision on remaining risks; no live data, no real payment, no claims of compliance.

Slices, in order: Full security/eval pass; restore drill; offline or approved synthetic deployment; portfolio documentation.

Evidence the owner reviews: Honest security results, rollback, documented limitations, recorded demo, no compliance claims.

Workflow: follow "Continuing the project" in CLAUDE.md. Planning and implementation are approved separately.

Deliver: summary of changed files, architecture decisions, test/security evidence, local run instructions, remaining risks and a short teaching explanation of the C# concepts used. Update PHASE-STATUS.md and evidence/phase-10/ with sanitized evidence, and mark READY_FOR_REVIEW only if gate passes. Do not mark ACCEPTED yourself, start next phase, push/deploy, or spend credits without owner authorization. Stop for Dr. Tony's review.
```
