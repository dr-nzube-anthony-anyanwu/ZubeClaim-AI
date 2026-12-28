# Threat register

ZubeClaim AI | Started in Phase 01, 28 December 2026 | Owner of all risks: Dr. Anthony Anyanwu

Works with docs/10-THREAT-MODEL.md. Review it in every phase. "Tested" means an automated test or scan exists; results are in the phase's verification report.

| ID | Threat | Control now | Evidence | Status | Remaining risk and next step |
|---|---|---|---|---|---|
| TR-01 | Endpoint exposed by mistake | Default deny; an exact list of public addresses | `DefaultDenyTests` | Tested | Repeat for each new feature |
| TR-02 | Stolen or guessed sign-in | Two-step sign-in for privileged roles, lockout, rate limits, one-time codes, same answer for every failure | `SignInTests` | Tested | Passwords are not compared with leaked-password lists |
| TR-03 | Secrets committed to Git | Ignore rules, commit check, Gitleaks | Commit check tests, `scan.sh` | Tested | A scan can miss unusual formats; review staged files |
| TR-04 | Sensitive data in logs or errors | Route patterns only; exception type without message | `PrivateLoggingTests`, `SafeErrorTests` | Tested | Repeat for each new feature |
| TR-05 | Setup mistake hidden as an outage | Bad settings stop startup; an outage only fails readiness | `RealProcessTests` | Tested | None known |
| TR-06 | Database account too powerful | Separate owner and API accounts; row-level security | `RealDatabaseTests`, `RowSecurityTests` | Tested | Repeat for each new table |
| TR-07 | Local services reachable from the network | Everything listens on 127.0.0.1 | `RealProcessTests`, port check | Tested | Repeat before any deployment |
| TR-08 | Injected scripts, framing | Nonce-based content policy, fixed headers | Frontend tests | Tested | Development mode is looser; never expose it |
| TR-09 | Vulnerable or malicious package | Exact versions, lock files, one source, no install scripts, enforced audits | Build and scans | Tested | New advisories appear daily; rescan regularly |
| TR-10 | Tampered scanner or CI step | SHA-256 checks, signature check for Trivy, actions pinned by commit | `install-scanners.sh`, `ci.yml` | Partly tested | CI has not run on GitHub |
| TR-11 | Oversized, slow or excessive requests | Size and header limits; 10 credential attempts and 600 requests a minute per caller | `ResponseHeaderTests`, `SignInTests` | Tested | Limits are per server and kept in memory |
| TR-12 | Traffic read on the network | HTTPS for the browser; TLS 1.2 or newer; cookies refused without it | Website tests | Tested | The step from website to API is plain HTTP inside this computer only |
| TR-13 | Local secrets read from disk | Owner-only files outside the repository | Permission check | Accepted for synthetic data | User-secrets are not encrypted; use a secret store when deployed |
| TR-14 | Sign-in keys stolen with the database | Keys encrypted with a certificate kept outside it | `KeyProtectionTests` | Startup tested | Protect and back up the certificate separately when deployed |
| TR-15 | Other projects' data damaged | Separate container, volume and network; no prune commands | Before and after comparison | Tested | Local database has no backup yet; it holds no data |
| TR-16 | Known vulnerabilities in the PostgreSQL image | Local only, restricted login, no Linux privileges, no data; narrow exceptions with an expiry date | Trivy scan | Accepted by owner, 28 December 2026 | 105 findings had no fix. Recheck each phase and before deployment; exceptions expire 31 March 2027 |
| TR-17 | ESLint 9 no longer supported | Development tool only; npm audit | npm audit | Accepted by owner, 28 December 2026 | Move to ESLint 10 when Next.js's lint plugins accept it |
| TR-18 | One organization reads or changes another's data | API checks plus database rules | `SeparationTests`, `RowSecurityTests` | Tested | Account names and emails have no database-level separation |
| TR-19 | Another website acts through a signed-in browser | Anti-forgery token on every change, strict cookies | `RequestForgeryTests` | Tested | None known |
| TR-20 | Stolen or reused invitation | 256-bit secret, only its hash stored, one use, 3 days, tied to one email | `SeparationTests` | Tested | Invitation files are readable by anyone using this Ubuntu account |
| TR-21 | Lost password or phone locks a person out | Recovery codes; administrators can reset their own staff | `SignInResetTests` | Partly solved | An organization's only administrator, and anyone who belongs to several organizations, still cannot be reset |
| TR-22 | A clinic searches for insured people | Number and birth date both needed, same answer for both mistakes, limit on failures, active contract required | `EligibilityTests`, `CoverageSeparationTests` | Tested | A clinic with a contract can still confirm someone whose details it already has |
| TR-23 | Plan or price changed after publishing | Database refuses it for every account | `CoverageSeparationTests` | Tested | The PostgreSQL administrator could still remove the rule |
| TR-24 | Administrator takes over an account that reaches another organization | Reset refused, and checked again when the link is used | `SignInResetTests` | Tested | None known |
| TR-25 | Wrong coverage answer | Pure rules, date and money tests, "unknown" when information is missing | `CoverageRuleTests` | Tested | Yearly limits are not checked until Phase 04 |
