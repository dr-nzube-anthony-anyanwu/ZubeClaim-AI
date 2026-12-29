# Incremental implementation guide
## Set up the workspace
The working copy is in Ubuntu 22.04 on WSL 2 (ADR-010). From an Ubuntu terminal:
```bash
cd ~/projects/ZubeClaim-AI
code .
```
First-time setup: docs/22-LOCAL-SETUP.md. Use Linux tools, not the Windows versions under /mnt/c. Start Claude Code from root using your installed workflow (e.g. claude in terminal). Phase 00 checks environment; do not reinstall existing tools unnecessarily.
## Layout
```
backend/          .NET solution: src/ZubeClaim.{Domain,Application,Infrastructure,Api}, tests/
frontend/         Next.js website
infrastructure/   local database container
scripts/          setup, verify, scan and the commit check
docs/  evidence/  .github/workflows/
```
`ai-services/` holds the Python reading service and the learning experiment. Phase 09 adds `mobile/`. The tests that follow a claim through the whole system are in `frontend/tests/browser`.

Dependencies point inward: Api -> Infrastructure -> Application -> Domain. A test enforces this.

## Adding an API feature
1. Put rules in Domain, use cases in Application, and database or external access in Infrastructure.
2. In Api, add a class that implements `IEndpointModule` and register it in `Program.cs`. Its endpoints are private automatically.
3. For a new table: add a migration, enable row-level security, grant the API only what it needs, and use `ActorTransaction` to read it. `RowSecurityTests` fails if a table has no rules.
4. Write the refusal tests first: anonymous, wrong permission and, from Phase 02, wrong organization.
5. Never log request bodies, addresses, headers or exception messages.

## Every session
1. Read status and roadmap. Select approved phase; if previous gate not accepted, stop.
2. Paste corresponding prompt. Require plan, files and test cases. Approve material changes separately.
3. Implement small vertical slices. Verify using actual local test commands, inspect diff and review security.
4. Store sanitized evidence with commands and result counts. Record blockers, known risks and ADRs.
5. Owner reviews and explicitly accepts phase. A new session can resume from PHASE-STATUS.md.
## Verification by owner
Ask Claude to show the changes, explain key C# concepts and walk through a real smoke test. Independently verify the local app behavior, check no hardcoded secrets or fake metrics, ask for failed/skipped tests. Never accept based on a screenshot alone. 
## Resume prompt
Read all permanent instructions and current status, inspect Git and evidence. Summarize current phase, prior acceptance and blockers. Do not start new work until I specify the authorized phase. Preserve local modifications; propose only remaining tasks and tests.
