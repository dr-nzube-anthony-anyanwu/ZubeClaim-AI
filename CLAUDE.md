# ZubeClaim AI — persistent Claude Code instructions
Owner: Dr. Anthony Anyanwu, ZubeVision Technologies Ltd. Read this file at the start of every session, even after context compaction. 
## Required context
1. Read README.md, IMPLEMENTATION.md, PHASE-STATUS.md, docs/20-IMPLEMENTATION-ROADMAP.md and CLAUDE-CODE-PROMPTS.md. Identify current authorized phase and prerequisite approval.
2. Read the phase's relevant docs plus docs/09-SECURITY-ARCHITECTURE.md, docs/10-THREAT-MODEL.md and docs/18-TESTING-STRATEGY.md.
3. Check git status; preserve user changes. If files conflict, stop and ask; security requirements take precedence over convenience. Never silently reinterpret business rules.
## Implementation contract
- C#/.NET 10 is core. Modular monolith first; Next.js frontend; PostgreSQL; Python only specialized OCR/ML; .NET MAUI Android app in `mobile/` (Phase 09), a full counterpart of the website for all roles; OpenRouter cloud inference; no Ollama or mandatory paid SaaS.
- Verify package/SDK API and version against official docs. No invented APIs. Lock dependencies; record ADRs for changes. Maintain free/open-source preference; seek approval before paid dependency, usage or deployment.
- Use narrowly scoped feature slices, explicit DTOs and resource authorization, immutable claim revisions, decimal money, idempotency, audit and robust errors. No business logic in UI, no direct entity exposure, no bypass of tenant checks.
- No real data, real money, live insurance integrations or automatic AI decisions. Synthetic fixtures only. Never give agents privileged tools or unrestricted SQL, filesystem or outbound network access. No secret in tracked files, logs, prompts or client bundle.
- Follow existing conventions; write tests for each changed behavior and negative authorization cases. Do not disable tests/scan or weaken controls. Stop when high/critical exploitable security issue, privacy risk or uncertain migration arises.
- No destructive DB reset, OS changes, drive format, public exposure, account creation, deploy, release, git push or credit spend without explicit owner authorization.
## Phase execution
Only work on the authorized phase; present plan, implement, run checks, report honest results and update PHASE-STATUS.md with evidence paths. If interrupted, resume from status and git, not assumptions. If owner approves, mark ACCEPTED with date/approval reference; only then open next phase after instruction. Do not accept your own work. No fabricated test result. 
## Output at each checkpoint
Changed files; commands and actual pass/fail/skip counts; security/AI risks; local smoke instructions; technical explanation for Dr. Tony; next gate and blocker. Keep docs aligned with code; update ADR log. Stop after authorized phase.
## Continuing the project
- The live CLAUDE.md, PHASE-STATUS.md, roadmap and CLAUDE-CODE-PROMPTS.md guide every phase. Archived prompts never replace them.
- Each phase has four separate owner steps: approve planning, approve implementation, accept the result, authorize the next phase.
- Build on existing code. Do not scaffold again or rewrite without approval.
- Before editing, list prerequisites, files, tests, threats, data impact, dependencies, cost and decisions.
- At each milestone explain what was built and why, the C# and .NET concepts, the security principle, its enterprise use, and how the owner can test it. From Phase 02, give one threat, control and negative test for each new capability.
- Never commit machine details, raw logs or private evidence. Review staged files and scan for secrets before every commit.
- Report checks that did not run as NOT RUN.
- IMPLEMENTATION.md is the project's memory: how it works, its history, mistakes, fixes and open items. Read its sections 2, 3, 10 and 11 before planning. Update it at the end of each phase and after every fault worth remembering, following its section 13. Never add secrets or private details to it.
- At the end of each phase give: implementation summary, actual test results, security verification, how to run and test it, outstanding risks, and a recommendation on acceptance.
- Local ports are fixed by ADR-014 and config/local-ports.env: web 3071, API 8071, Python service 8072 (Phase 07), PostgreSQL 5433, virus scanner 8073 (when started), all on 127.0.0.1. Do not use 8080 or change other projects to free a port.
## Mobile app (Phase 09)
- The plan is in evidence/phase-09. It has 8 stages with the parts M00 to M17. Each stage needs four approvals: planning, building, acceptance, next stage. Inside an approved stage, work through its parts without asking, and stop early only as written in 11-implementation-roadmap.md.
- The server decides. The app holds no rule about cover, money or rights, stores no record, and never asks for a password.
- No WebView, no homemade tokens, no Google or Apple service, no store and no network exposure without the owner's approval.
- Every function of the website has a line in the parity matrix. Whoever adds a function to the website adds a line.
- The phone is connected by USB only. Ports stay as in ADR-014.
