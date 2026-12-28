# Phase 01: starter kit import plan

Date: 28 December 2026. Status: **approved by the owner, 28 December 2026**. Read with the [implementation plan](implementation-plan.md) and [ARCHITECTURE-DECISIONS.md](../../ARCHITECTURE-DECISIONS.md).

## Checks done
- The owner confirmed that they added `starter-kit/`. All 43 listed files match its checksum list; there are no extra files, links or executables. Gitleaks found no leaks.
- Phase 00 acceptance is recorded in PHASE-STATUS.md. The workspace is the Ubuntu copy.
- No kit file has the same path as an existing project file.
- The kit's code was read, not compiled. Its own notes say it has never been built.

## File by file
**As is** = copy unchanged. **Change** = copy, then correct in the same milestone. The original kit stays untouched in `starter-kit/`.

| Kit file (under `foundation/`) | Goes to | Action |
|---|---|---|
| `.editorconfig` | root | As is |
| `.gitignore` | root | Change: add log and scan output |
| `.env.example` | root | As is |
| `backend/global.json` | **root** | Change location, so the SDK version applies everywhere |
| `backend/ZubeClaim.slnx` | `backend/` | As is |
| `backend/Directory.Build.props` | `backend/` | Change: high and critical advisories stop the build; low and moderate are warnings to review, so a new minor advisory cannot block all work |
| `backend/src/ZubeClaim.Domain/*` (2) | same | As is |
| `backend/src/ZubeClaim.Application/*` (2) | same | As is |
| `backend/src/ZubeClaim.Infrastructure/*.csproj`, `ZubeClaimDbContext.cs` | same | Change project file: version moves to one central file |
| `backend/src/ZubeClaim.Infrastructure/Persistence/PostgresProbe.cs` | same | Change: reuse one connection source |
| `backend/src/ZubeClaim.Api/Program.cs` | same | Change: split into small files; see "Corrections" |
| `backend/src/ZubeClaim.Api/Security/ClosedAuthenticationHandler.cs` | same | As is |
| `backend/src/ZubeClaim.Api/Health/DatabaseReadiness.cs` | same | As is |
| `backend/src/ZubeClaim.Api/*.csproj`, `appsettings.json`, `launchSettings.json` | same | Change settings: add request limits and log levels |
| `backend/tests/ZubeClaim.Tests/*` (2) | same | Change: newer test packages; keep the three tests and add the rest |
| `frontend/package.json` | `frontend/` | Change: versions; add a test script |
| `frontend/tsconfig.json`, `eslint.config.mjs`, `postcss.config.mjs` | same | As is, if they pass with the newer versions |
| `frontend/next-env.d.ts` | none | Not imported; Next.js generates it |
| `frontend/next.config.ts` | same | Change: the content policy moves to `proxy.ts`; image optimization off |
| `frontend/app/layout.tsx`, `globals.css` | same | As is |
| `frontend/app/page.tsx` | same | Change: use `Link` for the home link (the current `<a href="/">` is expected to fail the lint rule); add real API status |
| `infrastructure/compose.yaml` | same | Change: memory limit and reduced container privileges |
| `infrastructure/README.md` | same | Change: match the final setup script |
| `scripts/verify-foundation.sh`, `scan-foundation.sh` | same | Change: a vulnerable .NET package must fail the check; the kit only prints a report |
| `ci-template/ci.yml.example` | `.github/workflows/ci.yml` | Change: real action commits and all security scans |

| Kit document | Action |
|---|---|
| `THREAT-REGISTER-STARTER.md` | Merge into `docs/21-THREAT-REGISTER.md` |
| `PHASE-01-VALIDATION.md` | Use as an extra checklist in M7 |
| `NEXT-PHASE-WORKFLOW.md` | Merge its phase slices into the live prompts; decision D7 |
| `PERSISTENT-WORKFLOW-ADDENDUM.md` | Merge into CLAUDE.md; decision D7 |
| `ALL-PHASE-PROMPTS-REFERENCE.md` | Not imported. Identical to the live prompts except for the old Phase 00 gate |
| `START-HERE.md`, `IMPORT-AND-RESUME-PROMPT.md`, `PACKAGING-CHECKS.md`, `SHA256SUMS` | Stay in the kit |

New files not in the kit: `.gitattributes`, `Directory.Packages.props`, `NuGet.config`, lock files, request ID and logging code, startup checks, `proxy.ts`, frontend tests, the database setup script and most backend tests.

## Corrections to Program.cs
| Now | Problem | Change |
|---|---|---|
| All Microsoft, System and Npgsql logs off | Hides startup failures and security warnings | Keep warnings and errors; test that marker secrets never appear |
| Error log says only "Unhandled request failure" | Cannot be investigated | Add exception type and request ID, never the message |
| Request log has only the status code | Cannot trace a request | Add method, route pattern, duration and request ID |
| `/api/v1/foundation/protected` exists in every environment | Test-only address in production builds | Development and testing only |
| Missing connection string gives "unavailable" | A setup mistake can go unnoticed | Stop at startup with a safe message |
| Error handling written inline | Hard to test and reuse | Use .NET's exception handler interface |

## Conflicts between the kit and the plan
| # | Conflict | Proposed answer |
|---|---|---|
| K1 | The kit creates one restricted database login now and leaves application and migration roles to Phase 02. My first plan created an owner role now | **Follow the kit.** The roadmap also puts role separation in Phase 02. Plan and ADR-013 corrected |
| K2 | The kit includes Tailwind; my first plan left it out | **Keep Tailwind.** It is in the approved stack, and 4.3.5 passed the compatibility and vulnerability checks |
| K3 | Kit package versions are older; Next.js 16.1.6 has critical advisories | Use the versions in the implementation plan |
| K4 | The kit asks the owner to type the database passwords | Use a script that generates random passwords without displaying them. You can still set your own |
| K5 | The kit wants locally reviewed Semgrep rules | Download one fixed version of the official rules, outside the project. Their licence is separate (Semgrep Rules License v1.0), so they will not be committed |
| K6 | The kit ignores all of `evidence/phase-00/` | Agree. A sanitized setup guide is added as `docs/22-LOCAL-SETUP.md` |

## Order of import
Each step follows a milestone in the implementation plan and ends with a passing check and a commit.
1. M0: ignore rules first, then document review, secret scan, `git init`, first commit. `starter-kit/` is never committed.
2. M1: solution, project files and central versions; create and review lock files; build.
3. M2 and M3: API code with corrections, then tests.
4. M4: database profile. M5: frontend. M6: scans and CI. M7: documents and evidence.

Files are added to Git by name after review, never with `git add .`.

## Proposed addition to CLAUDE.md (D7)
The existing file stays word for word. This section would be added at the end:

> ## Continuing the project
> - The live CLAUDE.md, PHASE-STATUS.md, roadmap and CLAUDE-CODE-PROMPTS.md guide every phase. Archived prompts never replace them.
> - Each phase has four separate owner steps: approve planning, approve implementation, accept the result, authorize the next phase.
> - Build on existing code. Do not scaffold again or rewrite without approval.
> - Before editing, list prerequisites, files, tests, threats, data impact, dependencies, cost and decisions.
> - At each milestone explain what was built and why, the C# and .NET concepts, the security principle, its enterprise use, and how the owner can test it. From Phase 02, give one threat, control and negative test for each new capability.
> - Never commit machine details, raw logs or private evidence. Review staged files and scan for secrets before every commit.
> - Report checks that did not run as NOT RUN.
