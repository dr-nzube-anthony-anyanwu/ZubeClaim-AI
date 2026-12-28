# Phase 01: implementation plan for owner review

Date: 28 December 2026. Status: **approved by the owner, 28 December 2026**. This is the plan as approved, with machine details removed; results are in the verification report. ADR texts: [ARCHITECTURE-DECISIONS.md](../../ARCHITECTURE-DECISIONS.md). Starter kit: [import-plan.md](import-plan.md), which gives the final file list where the two differ.

## 1. Git configuration
| Check | Result |
|---|---|
| Name | Set |
| Email | A no-reply address is required for this repository; a commit check enforces it |
| Default branch | `main` |

Every commit permanently stores the email address. See decision D1.

## 2. Implementation sequence
Work stops at the end of Phase 01. Each milestone ends with a passing check, a commit and the short learning explanation you asked for.

| Milestone | Work | Finished when |
|---|---|---|
| M0 Repository | Ignore rules, document review, secret scan, then `git init` and first commit | Scan is clean; private files are not tracked |
| M1 Solution | Four projects and a test project; build settings; locked packages | Build has 0 warnings; dependency-rule test passes |
| M2 Default deny | Reject-all scheme, fallback policy, 401 and 403 responses | Anonymous request to the test endpoint gets 401 |
| M3 Safe operation | Health endpoints, ProblemDetails, request IDs, logging without sensitive data, security headers, request limits, settings checked at startup | Tests T01 to T20 pass |
| M4 Database | ZubeClaim-only PostgreSQL, one restricted application role, readiness check | Tests T21 to T25 pass; other Docker resources unchanged |
| M5 Frontend | Next.js shell showing the real API status, security headers | Lint, type check, tests and build pass |
| M6 Scans and CI | Trivy, Semgrep, dependency audits, SBOM, CI workflow, one verify script | Local scans run and findings are reviewed |
| M7 Close-out | Threat register, documents, evidence, clean-copy build | Everything below passes; status set to READY_FOR_REVIEW |

Not included: sign-in, users, organizations, business tables, migrations, OpenAPI, claims, AI and shadcn/ui. OpenAPI starts with the first real endpoints in Phase 02; shadcn/ui starts in Phase 06. The database owner and migration roles start in Phase 02.

## 3. Proposed structure
```
ZubeClaim-AI/
  .editorconfig  .gitattributes  .gitignore  .env.example
  global.json                      # .NET SDK 10.0.116, patch updates only
  .vscode/settings.json            # already created: Copilot off here
  .github/workflows/ci.yml
  backend/
    ZubeClaim.slnx  Directory.Build.props  Directory.Packages.props  NuGet.config
    src/
      ZubeClaim.Domain/            # AssemblyMarker.cs only; no invented business code
      ZubeClaim.Application/       # AssemblyMarker.cs, Abstractions/IDatabaseProbe.cs
      ZubeClaim.Infrastructure/    # DependencyInjection.cs
        Persistence/               # ZubeClaimDbContext.cs, DatabaseOptions.cs, DatabaseProbe.cs
      ZubeClaim.Api/
        Program.cs  appsettings.json  appsettings.Development.json
        Properties/launchSettings.json
        Security/                  # RejectAllAuthenticationHandler, AuthorizationSetup, SecurityHeadersMiddleware
        Observability/             # CorrelationIdMiddleware, RequestLoggingMiddleware
        Errors/                    # GlobalExceptionHandler, ProblemDetailsSetup
        Health/                    # HealthEndpoints, DatabaseHealthCheck
        Diagnostics/               # ProtectedProbeEndpoint
    tests/ZubeClaim.Tests/
      Architecture/  Security/  Errors/  Observability/  Health/  Persistence/  Support/
  frontend/
    package.json  package-lock.json  .npmrc  tsconfig.json  eslint.config.mjs
    next.config.ts  proxy.ts       # security headers and per-request CSP nonce
    app/  layout.tsx  page.tsx  globals.css  error.tsx  not-found.tsx
    lib/  security-headers.ts  api-status.ts
    tests/  security-headers.test.ts  api-status.test.ts  bundle-secrets.test.ts
  infrastructure/
    compose.yaml                   # PostgreSQL only
    postgres/init-roles.sh
  scripts/  setup-local-db.sh  install-scanners.sh  verify.sh
  docs/21-THREAT-REGISTER.md
  evidence/phase-01/
```
Each .NET project also has a `.csproj` and a `packages.lock.json`. `backend/` holds the ZubeClaim.Infrastructure code project; the top-level `infrastructure/` folder holds only local setup files.

Documents to update: README, IMPLEMENTATION, PHASE-STATUS, ARCHITECTURE-DECISIONS, docs/06, 12, 18, 19 and 20.

## 4. Architecture
```
Browser -> Next.js 127.0.0.1:3071 -> ASP.NET Core API 127.0.0.1:8071 -> PostgreSQL 127.0.0.1:5433
Api -> Application -> Domain
Api -> Infrastructure -> Application, Domain
```
Ports were changed from 3000 and 8080 at the owner's request after approval (ADR-014). Local HTTP is limited to this computer. HTTPS is needed before Phase 02 introduces the Secure sign-in cookie.

Existing decisions for review: ADR-001, 002, 003, 006, 008, 009. New: **ADR-011** default deny before sign-in, **ADR-012** dependency policy, **ADR-013** database roles and secrets.

## 5. Dependencies
Versions were checked against the official registries on 28 December 2026. The .NET set was test-restored on .NET 10 in temporary storage: **no known vulnerabilities**, and all licences are MIT, Apache-2.0 or PostgreSQL. That test included three packages that are no longer proposed.

| Component | Version | Licence | Why |
|---|---|---|---|
| .NET SDK / runtime | 10.0.116 / 10.0.16 | MIT | Installed; the runtime is the current patch |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | PostgreSQL | Database access. 11.x is for a newer .NET |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT | Tests the real API in memory |
| xunit.v3 | 4.0.4 | Apache-2.0 | Tests |
| xunit.runner.visualstudio | 4.0.2 | Apache-2.0 | Runs tests from `dotnet test` and VS Code |
| Microsoft.NET.Test.Sdk | 18.13.0 | MIT | Test host |
| next, eslint-config-next | 16.5.3 | MIT | Frontend and its lint rules |
| react, react-dom | 19.3.1 | MIT | Frontend |
| tailwindcss, @tailwindcss/postcss | 4.3.5 | MIT | Styling, from the approved stack and the starter kit |
| typescript | **6.0.3** | Apache-2.0 | 7.x is not accepted by the lint plugins |
| eslint | **9.39.5** | MIT | 10.x is not accepted by three of the lint plugins |
| @types/node, @types/react, @types/react-dom | 24.19.5, 19.3.4, 19.3.0 | MIT | Types |
| PostgreSQL image | 17.12-bookworm | PostgreSQL; the image's Debian packages have their own licences | `sha256:b05ed042e6779f57c6a9b67eb475035c254a7ac8b6dfb1280491aa5bd83da3b8` |
| Trivy | 0.77.0 | Apache-2.0 | SHA-256 `c9504e6ff8184b91e8e7266c84ad8538f76347f1e5488e07cb083855883cd9a6` |
| Semgrep CE | 1.190.0 | LGPL-2.1-or-later | Runs separately, not shipped. Its rules have a separate licence to check at install |
| actions/checkout | v7.0.1 | MIT | `3d3c42e5aac5ba805825da76410c181273ba90b1` |
| actions/setup-dotnet | v6.1.0 | MIT | `0f4a354dd5547a28c70b7853dbd95d5b67886e73` |
| actions/setup-node | v7.2.0 | MIT | `8fccf151e3ba8038c300f83b40c8fd1e94f9c5ce` |

Frontend test result: **all versions are compatible, with 0 known vulnerabilities** among 490 listed packages (many are optional, for other systems). The test also included Vitest, which is not proposed. Only one listed package (`fsevents`, macOS only) has an install script. Most licences are MIT, Apache, ISC or BSD. For your review: `sharp`, an optional image library that Next.js brings in, includes LGPL-3.0 parts; it will not be used, and image optimization will be turned off. `caniuse-lite` data is CC-BY-4.0, and the development-only `axe-core` is MPL-2.0. None requires payment.

Kept out on purpose: logging, dependency-rule and frontend test libraries. .NET and Node 24 already provide enough for this phase.

**Trivy:** its March 2026 compromise affected release 0.69.4, images 0.69.5 and 0.69.6, and its GitHub Actions. Version 0.77.0 was released on 1 December 2026. A checksum from the same download site does not prove who made the file, so its signature will also be checked with cosign 3.1.7, used temporarily and not kept.

## 6. Security controls and threats
| Threat | Control in Phase 01 | Test |
|---|---|---|
| Endpoint left open by mistake | Fallback policy denies by default; exact public list | T01 to T06 |
| Forged identity header or token | Reject-all scheme ignores all credentials | T04 |
| Errors reveal internals | Generic ProblemDetails with a request ID | T09 to T11 |
| Sensitive data in logs | No bodies, query strings, cookies or authorization headers are logged; only the exception type | T12, T13 |
| Log injection through request IDs | Strict format; otherwise replaced | T14 |
| Health endpoint reveals configuration | One-word status only | T07, T08 |
| Oversized requests | 1 MiB limit and header timeouts | T16 |
| Clickjacking, content sniffing, injected scripts | Security headers and CSP with a per-request nonce | T15, F01 |
| Unsafe or missing settings | Startup stops with a message that contains no secret | T17, T18 |
| Exposure to the network | Loopback only, including the published database port | T19, T25 |
| Database account too powerful | The API uses a restricted role, never the administrator | T22 to T24 |
| Secrets in Git or browser files | Ignore rules, Gitleaks, built-file search | F03, S01 |
| Bypass of frontend request handling (several past Next.js advisories) | `proxy.ts` only sets headers; authorization is always in the API | T01 to T06 |
| Malicious or vulnerable dependency | Lock files, one source, audits, pinned hashes, install scripts off | S02 to S05 |
| CI misuse | Read-only permission, no stored secrets, actions pinned by commit | S06 |

Not solved in this phase: real sign-in, rate limiting, tenant isolation, antiforgery and HTTPS (Phase 02); upload security (Phase 04). There is no user data to protect yet.

The browser's development mode needs a looser CSP (`unsafe-eval`). The stricter version applies to production builds and is the one tested.

## 7. Tests and acceptance criteria
| ID | Test |
|---|---|
| T01 | Anonymous request to the protected test endpoint gets 401 |
| T02 | A new endpoint with no security setting gets 401 |
| T03 | Only the two health endpoints allow anonymous access |
| T04 | Made-up bearer token, cookie and identity headers still get 401 |
| T05 | With the test-only scheme: signed in gets 200; missing permission gets 403 |
| T06 | The test-only scheme is absent from the API; the test endpoint is not available in Production |
| T07 | `/health/live` works without the database |
| T08 | `/health/ready` gives 200 with the database and 503 without it, with no details |
| T09 | 401, 403, 404 and 500 use ProblemDetails |
| T10 | A 500 response has no exception text, stack trace or path |
| T11 | An unknown address reveals nothing useful |
| T12 | Marker secrets in the header, cookie, query, body and exception never reach the logs |
| T13 | Each request is logged with method, route pattern, status, duration and request ID |
| T14 | A bad request ID is replaced; a good one is kept |
| T15 | API security headers are present and the `Server` header is absent |
| T16 | An oversized body is refused |
| T17 | A missing connection string stops startup |
| T18 | Startup errors do not contain the password |
| T19 | The API listens only on loopback |
| T20 | Projects follow the dependency rules |
| T21 | The API connects to the test database |
| T22 | The application role is not a superuser and cannot bypass row security, create roles or create databases |
| T23 | The application role cannot create tables |
| T24 | The application role cannot switch to the administrator role |
| T25 | The database port is published only on 127.0.0.1 |
| F01 | Frontend security headers are correct and each nonce is different |
| F02 | API status shows "unavailable" when the API is down, never false success |
| F03 | Built browser files contain no server-only setting or marker secret |
| S01 | Gitleaks on files and on Git history |
| S02 | .NET packages: high or critical advisories fail the build |
| S03 | `npm audit`: high or critical findings fail the check |
| S04 | Trivy: packages, secrets, configuration and the database image |
| S05 | Software bill of materials (SBOM) created |
| S06 | Semgrep on code and workflow |

Database tests fail, not skip silently, if the database is missing.

**Acceptance criteria**

| # | Criterion |
|---|---|
| A | Two clean builds from a fresh copy succeed: locked .NET restore, build, test; `npm ci`, lint, type check, test, build |
| B | T01 to T06 pass |
| C | Settings tests and the secret scans pass |
| D | Both health endpoints are observed working in the running application |
| E | Documents match the code |
| F | Every high or critical finding is fixed, or shown not to be exploitable and reviewed by you |
| G | Existing Docker images, volumes and containers are unchanged apart from ZubeClaim's additions |

The CI workflow can be written and scanned locally, but **it cannot be proven until it runs on GitHub**. It will be reported as "not run".

## 8. Storage and system changes
| Item | Location | Estimated size |
|---|---|---|
| .NET packages | `~/.nuget` | 0.4 GB (test restore used 384 MB) |
| Frontend packages and build | `frontend/` | 0.6 to 1.0 GB |
| npm cache | `~/.npm` | 0.2 to 0.4 GB |
| PostgreSQL image | Docker | 0.4 to 0.6 GB |
| Database volume | Docker | 0.1 GB |
| Trivy and its database | Home folder | 0.5 to 1.2 GB |
| Semgrep | Its own environment in the home folder | 0.4 to 0.7 GB |
| Build output | `backend/` | 0.2 GB |
| **Total** | | **about 3 to 5 GB** |

All sizes except the .NET packages are estimates.

System changes: one container (`zubeclaim-postgres`), volume (`zubeclaim_pgdata`) and network (`zubeclaim_net`); the container is limited to 512 MB of memory and does not start automatically. Scanners go in your home folder. No administrator command is planned. Nothing changes on Windows or D:, and no cost is incurred.

Already changed during planning: `.vscode/settings.json` was added, and small .NET and npm caches were created in the home folder.

## 9. Contradictions and gaps in the documents
| # | Finding | Proposed answer |
|---|---|---|
| C1 | Phase 01 needs a "protected endpoint denied" test, but sign-in starts in Phase 02 | ADR-011 |
| C2 | Phase 00 reports and parts of PHASE-STATUS.md and ADR-010 described the development computer | Full records kept locally; sanitized versions committed |
| C3 | ADR-009 requires one origin, but docs/19 uses ports 3071 and 8071, which are two | Forward `/api` through the web origin, from Phase 02 |
| C4 | The roadmap lists Gitleaks and dependency scans; docs/12 also requires Semgrep, Trivy, SBOM and frontend tests | Follow the stricter list |
| C5 | The prompt says "create first ADR", but ADRs 001 to 010 exist | Start at ADR-011 |
| C6 | IMPLEMENTATION.md has a top-level `tests/` folder; the roadmap puts Tests in the solution | Tests in the solution now; add `tests/` when cross-system tests exist in Phase 06 |
| C7 | ADR-002 mentions pgvector, but the approved container is plain PostgreSQL 17 | Debian-based image now; separate ADR if Phase 08 needs pgvector |
| C8 | README still says to check the SSD and start Phase 00; the roadmap and docs/19 use `python`, but Ubuntu has `python3` | Correct in M7 |
| C9 | docs/08 allows "reviewer/member" to file appeals; docs/03 gives appeals to members only | No effect now. You decide before Phase 04 |
| C10 | docs/08 mentions bearer tokens for mobile, but no provider is chosen | No effect now. Decide in Phase 09 (ADR-007) |
| C11 | docs/19 suggests hosting the frontend and API with different companies, which conflicts with ADR-009 unless requests are forwarded | Resolve before any deployment |

## 10. Git commit strategy
- One branch, `main`, local only. No remote will be added.
- One commit per finished milestone or logical change, only when the build and tests pass.
- Message style: `type(scope): summary`, for example `feat(api): deny anonymous access by default`.
- Before every commit: review the staged files and run a redacted Gitleaks scan on them.
- No history rewriting, forced changes or skipped checks. Mistakes are corrected with new commits.
- Commits I create end with a `Co-Authored-By: Claude` line, so AI assistance is visible. Tell me if you prefer otherwise.

| # | Planned commit |
|---|---|
| 1 | `chore(repo): add blueprint, ignore rules and editor settings` |
| 2 | `docs(adr): record approved ADRs 001-003, 006, 008, 009, 011-013` |
| 3 | `build(backend): add .NET 10 solution with locked dependencies` |
| 4 | `feat(api): deny anonymous access by default` |
| 5 | `feat(api): add health checks, safe errors and private logging` |
| 6 | `feat(db): add local PostgreSQL with least-privilege roles` |
| 7 | `feat(web): add Next.js shell with security headers` |
| 8 | `ci: add build, test and security checks` |
| 9 | `docs(phase-01): add threat register and verification evidence` |

## Owner decisions
D1 to D7 approved on 28 December 2026: no-reply commit email for this repository, private records kept out of Git, ADR texts, a development environment restart when needed, starter kit import with corrections, both plans, and permanent workflow rules.

## 11. Starter kit review
The owner added the `starter-kit` folder on 28 December 2026. All files match its own checksum list. It was read only: nothing was run, imported or changed. The kit says its code has never been compiled.

**Reuse:** the solution layout, reject-all authentication handler, database probe, health checks, Compose file, page design and tests. They follow the same design as this plan. Its idea of keeping database passwords in an owner-only folder **outside** the project (`~/.config/zubeclaim-ai`) is adopted.

**Correct before use:**
| Kit | Problem | Correction |
|---|---|---|
| Next.js 16.1.6 | 42 known advisories: 4 critical, 14 high, 20 moderate, 4 low. The critical ones allow remote code execution in some setups | 16.5.3, none listed |
| Other frontend and test packages | Older than the tested set | Versions in section 5 |
| All Microsoft, System and Npgsql logs turned off | Hides startup and security problems | Keep warnings, filter sensitive data, add request IDs |
| Content policy does not restrict scripts | Little protection from injected scripts | Nonce-based policy |
| Database: only an administrator role is created | The restricted role is left as a manual step | A setup script creates it (ADR-013) |
| Missing database setting only shows as "unavailable" | A setup mistake can go unnoticed | Stop at startup with a safe message |
| Three tests | Do not cover logs, errors, unknown endpoints, 403 or the real database | T01 to T25 |
| CI file has placeholders and no security scans | Cannot be used as it is | Section 5 versions and all scans |

**Git:** `starter-kit/` and `evidence/phase-00/` will be ignored, as the kit suggests. The kit's archived phase prompts will not replace the live ones, because they contain the old Phase 00 gate. Its workflow addendum would change CLAUDE.md, so it is not merged without your approval (D7).
