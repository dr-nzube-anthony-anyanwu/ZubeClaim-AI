# Incremental implementation guide
## Set up the workspace
The working copy is in Ubuntu 22.04 on WSL 2 (ADR-010). From an Ubuntu terminal:
```bash
cd ~/projects/ZubeClaim-AI
code .
```
First-time setup: docs/22-LOCAL-SETUP.md. Use Linux tools, not the Windows versions under /mnt/c. Start Claude Code from root using your installed workflow (e.g. claude in terminal). Phase 00 checks environment; do not reinstall existing tools unnecessarily.
## Expected layout after Phase 01 (not created yet)
```
ZubeClaim-AI/
  CLAUDE.md  AGENTS.md  README.md  SECURITY.md
  IMPLEMENTATION.md  PHASE-STATUS.md
  CLAUDE-CODE-PROMPTS.md  ARCHITECTURE-DECISIONS.md
  docs/
  backend/  # .NET solution, domain/application/infrastructure/API/tests
  frontend/ # Next.js
  ai-services/ # Python added in phase 07
  mobile/ # MAUI added in phase 09
  infrastructure/ # optional Compose, configuration
  tests/  # cross-system test suites
  evidence/ # sanitized phase outputs
  .github/workflows/
```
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
