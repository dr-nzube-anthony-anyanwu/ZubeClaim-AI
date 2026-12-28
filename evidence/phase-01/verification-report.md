# Phase 01: verification report

Date: 28 December 2026. Code tested: commit `2d1c06c`. Result: **ACCEPTED by the owner, 28 December 2026**. Phase 02 is not authorized.

## Acceptance criteria
| # | Criterion | Result | Evidence |
|---|---|---|---|
| A | Two clean builds from fresh copies | PASS | Both: 0 warnings, 0 errors, all tests passed, no files changed; 85 and 88 seconds |
| B | Anonymous and forged access refused | PASS | `DefaultDenyTests`; also seen in the running API (401) |
| C | Secure settings and secret scans | PASS | Settings tests; Gitleaks on files and Git history |
| D | Health seen working in the running application | PASS | See "Live check" |
| E | Documents match the code | PASS | README, guide, ADRs, specifications, threat register and prompts updated |
| F | High and critical findings fixed, or shown not exploitable and **reviewed by the owner** | PASS | Reviewed and accepted by the owner; see "For your review" |
| G | Other Docker resources unchanged | PASS | Only one image, container, volume and network were added, all for ZubeClaim |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, including the real database and separate API processes | 79 | 0 | 0 |
| Frontend code | 13 | 0 | 0 |
| Frontend production build, running | 5 | 0 | 0 |
| **Total** | **97** | **0** | **0** |

**Do the tests catch mistakes?** Four faults were added on purpose to a throwaway copy: default deny removed, exception text logged, server name shown, and one header removed. All four were detected, by 17 failing tests.

## Security scans
| Scan | Result |
|---|---|
| Gitleaks 8.30.1, files and Git history, redacted | No leaks |
| .NET packages, direct and indirect | 5 projects, 0 advisories |
| npm audit | 0 vulnerabilities |
| Semgrep CE 1.190.0 | 251 rules, 52 files, 0 findings |
| Trivy 0.77.0, project | 0 high or critical |
| Trivy 0.77.0, PostgreSQL image | Passes with 30 reviewed exceptions; 105 findings have no Debian fix. See below |
| Software bill of materials | Created locally, 246 components |

**Do the gates work?** Each was given something bad and refused it: a package with a known high advisory stopped both the restore and the check; Semgrep found a planted SQL injection; Gitleaks found planted keys; the commit check refused a personal email, a private report, a `.env` file and a planted key. When the npm service did not answer, the scan failed instead of passing.

## Live check
| Step | `/health/live` | `/health/ready` | Website |
|---|---|---|---|
| Database running | 200 | 200 | "API and database are ready" |
| Database stopped | 200 | 503 | "API or database is unavailable" |
| Database started again | 200 | 200 | "API and database are ready" |

- The API never stopped or needed a restart. With a missing or unsafe connection setting it exits with code 1 and names the setting, not its value.
- Ports 3071, 8071 and 5433 listen only on 127.0.0.1 in Ubuntu and Windows, and could not be reached through the computer's network address in Ubuntu. The website opens from Windows.

## For your review
1. **PostgreSQL image, 30 fixable findings in `gosu`** (1 critical, 29 high). `gosu` is a small startup helper in the official image. Its compiled code was inspected and does not contain the affected parts, and it handles no network data. The exceptions in `.trivyignore.yaml` cover only this file and expire on 31 March 2027.
2. **PostgreSQL image, 105 findings without a Debian fix** (3 critical, 102 high), in system libraries. The critical ones are in sqlite, libxml2 and zlib. They were **not** individually shown to be harmless. Exposure is limited: this computer only, one restricted login, no Linux privileges and no data. The scan ignores findings that cannot be fixed, so recheck the image each phase and before any deployment.
3. **ESLint 9.39.5 is no longer supported** by its authors. Three plugins used by Next.js's lint package do not accept version 10 yet. It is a development tool, is not part of the website, and has no known vulnerability.

## Not run or not finished
- **CI on GitHub: NOT RUN.** The workflow was checked only by local scans. It needs a remote repository.
- **HTTPS and rate limiting:** not built. Both are required in Phase 02, HTTPS before sign-in.
- Request header limits and timeout are configured but have no automated test.
- Sign-in protection keys are created by .NET without encryption. They are unused now; decide in Phase 02 (TR-14).

## Changes from the approved plan
- Ports changed at the owner's request (ADR-014). `PortAssignmentTests` keeps every file consistent.
- Two planned test packages were not needed with .NET 10's test runner.
- The database image was downloaded without credentials, so the development environment restart was not needed.

## Problems found and fixed on the way
- Wrong settings first produced a full .NET stack trace in the log. Settings are now checked before the server starts.
- The starter kit's settings file could not turn off the server name header; it is now set in code and tested.
- Two fake values in tests looked like real secrets to the scanner. They were rewritten rather than ignored.
- The secret scan flagged random keys that Next.js creates in its build folder. Only generated folders are now skipped in the file scan; the commit and history scans have no such exception.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 01 on 28 December 2026, including the three items under "For your review". The remaining risks stay open in docs/21-THREAT-REGISTER.md.
