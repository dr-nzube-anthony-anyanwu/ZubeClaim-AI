# Threat register

ZubeClaim AI | Started in Phase 01, 28 December 2026 | Owner of all risks: Dr. Anthony Anyanwu

Works with docs/10-THREAT-MODEL.md. Review it in every phase. "Tested" means an automated test or scan exists; results are in the phase's verification report.

| ID | Threat | Control now | Evidence | Status | Remaining risk and next step |
|---|---|---|---|---|---|
| TR-01 | Endpoint exposed by mistake | Default deny; only two health addresses are public | `DefaultDenyTests` | Tested | Resource and tenant rules: Phase 02 |
| TR-02 | Forged credentials | Every credential is rejected | `DefaultDenyTests` | Tested | Real sign-in and MFA: Phase 02 |
| TR-03 | Secrets committed to Git | Ignore rules, commit check, Gitleaks | Commit check tests, `scan.sh` | Tested | A scan can miss unusual formats; review staged files |
| TR-04 | Sensitive data in logs or errors | Route patterns only; exception type without message | `PrivateLoggingTests`, `SafeErrorTests` | Tested | Repeat for each new feature |
| TR-05 | Setup mistake hidden as an outage | Bad settings stop startup; an outage only fails readiness | `RealProcessTests` | Tested | None known |
| TR-06 | Database account too powerful | Restricted login; administrator refused by the API | `RealDatabaseTests` | Tested | Owner and migration roles, row-level security: Phase 02 |
| TR-07 | Local services reachable from the network | Everything listens on 127.0.0.1 | `RealProcessTests`, port check | Tested | Repeat before any deployment |
| TR-08 | Injected scripts, framing | Nonce-based content policy, fixed headers | Frontend tests | Tested | Development mode is looser; never expose it |
| TR-09 | Vulnerable or malicious package | Exact versions, lock files, one source, no install scripts, enforced audits | Build and scans | Tested | New advisories appear daily; rescan regularly |
| TR-10 | Tampered scanner or CI step | SHA-256 checks, signature check for Trivy, actions pinned by commit | `install-scanners.sh`, `ci.yml` | Partly tested | CI has not run on GitHub |
| TR-11 | Oversized or slow requests | 1 MiB body limit, header limits and timeout | `ResponseHeaderTests` | Body limit tested | Rate limiting: Phase 02 |
| TR-12 | Traffic read on the network | Local use only, no HTTPS yet | None | Open | HTTPS is required before sign-in is added in Phase 02 |
| TR-13 | Local secrets read from disk | Owner-only files outside the repository | Permission check | Accepted for synthetic data | User-secrets are not encrypted; use a secret store when deployed |
| TR-14 | Sign-in protection keys stored unencrypted | Not used yet; .NET creates them in the home folder | Startup warning seen in tests | Open | Decide key storage in Phase 02 before cookies are used |
| TR-15 | Other projects' data damaged | Separate container, volume and network; no prune commands | Before and after comparison | Tested | Local database has no backup yet; it holds no data |
| TR-16 | Known vulnerabilities in the PostgreSQL image | Local only, restricted login, no Linux privileges, no data; narrow exceptions with an expiry date | Trivy scan | Accepted by owner, 28 December 2026 | 105 findings had no fix. Recheck each phase and before deployment; exceptions expire 31 March 2027 |
| TR-17 | ESLint 9 no longer supported | Development tool only; npm audit | npm audit | Accepted by owner, 28 December 2026 | Move to ESLint 10 when Next.js's lint plugins accept it |
