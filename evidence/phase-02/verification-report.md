# Phase 02: verification report

Date: 28 December 2026. Code tested: commit `3b03ed0`, plus a later fix to the certificate script. Result: **ACCEPTED by the owner, 28 December 2026**. Phase 03 is not authorized.

## Acceptance criteria
| Criterion (roadmap) | Result | Evidence |
|---|---|---|
| FR-01 Onboarding and staff invitation, limited to the assigned organization | PASS | `SeparationTests`; live run |
| FR-02 Sign-in, sign-out, verification, two-step sign-in for privileged users, revocable sessions | PASS | `SignInTests`; live run |
| Two providers and two insurers kept apart | PASS | `SeparationTests`, `RowSecurityTests` |
| Insured members kept apart | PASS | Own insurer and the person only; provider, other insurer and platform operator see none |
| A reused database connection forgets the previous person | PASS | Tested on PostgreSQL directly and through our own code |
| No self-promotion | PASS | Refused by the API and, separately, by the database |
| Platform operator has no default access to members' records | PASS | `SeparationTests` |
| Cookie and cross-site request protection | PASS | `RequestForgeryTests`, `SignInTests` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 125 | 0 | 0 |
| Frontend code | 13 | 0 | 0 |
| Production website over HTTPS | 13 | 0 | 0 |
| **Total** | **151** | **0** | **0** |

Two clean builds from fresh copies: 0 warnings, 0 errors, no files changed.

**Do the tests catch mistakes?** Eight security controls were broken on purpose in throwaway copies: per-transaction identity, ended sessions, code reuse, invitation owner, anti-forgery, two-step requirement, encrypted secrets, and the API's organization check. Tests failed for each.

**Does the database hold on its own?** With the API's organization check deleted, all six separation tests still showed no data from another organization. Two expected answers had to change from "not found" to an empty list.

## Security scans
All passed: Gitleaks (files and history), .NET packages (6 projects, 0 advisories), npm (0 vulnerabilities), Semgrep, Trivy (project and database image) and the software bill of materials. The PostgreSQL image exceptions accepted in Phase 01 still apply (TR-16).

## Live run
Website, API and test database together: accept an invitation, set up two-step sign-in, open the staff list, invite a clerk, clerk accepts. The clerk was refused the staff list (403) and an unknown organization (404). A change without the anti-forgery token was refused (400). After sign-out, access ended (401). The API log contained no emails, passwords or invitation secrets.

## Not tested or not built
- **Signed-in pages were not clicked through in a real browser.** The sign-in and account pages were opened in Microsoft Edge while signed out and displayed correctly. The signed-in steps were run by a script through the same website address. The owner's review covers this gap; automated browser tests come in Phase 06.
- **No password reset, and no way for an administrator to reset a lost phone** (TR-21). Recovery codes are the only fallback.
- Passwords are not compared with lists of leaked passwords (TR-02).
- Account names and emails have no database-level separation (TR-18).
- Request header limits have no automated test.
- CI on GitHub: NOT RUN.

## Problems found and fixed
- Two missing settings at once made the API crash with a long error instead of its safe message.
- Started from another folder, the API ignored its settings file and used .NET's default port. It now always loads its own file.
- An early instruction for removing the local certificate could have removed other projects' certificates. It now names only this one.

## Additions beyond the approved plan
- `dotnet-ef` 10.0.16 (MIT), Microsoft's tool for creating database migrations. Development only.
- `ZubeClaim.DevTools`, a small local program that creates tables and fictional organizations. It refuses any database that is not local.
- A change-password address in the API. It has no screen yet.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 02 on 28 December 2026. The gaps listed above stay open in docs/21-THREAT-REGISTER.md.
