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
| TR-16 | Known vulnerabilities in the container images | PostgreSQL: local only, restricted login, no Linux privileges; narrow exceptions with an expiry date. ClamAV: local only, own network, runs only when needed | Trivy scan | Accepted by owner: PostgreSQL 28 December 2026, ClamAV 29 December 2026 | PostgreSQL 105 and ClamAV 77 findings had no fix. Recheck each phase and before deployment; exceptions expire 31 March 2027 |
| TR-17 | ESLint 9 no longer supported | Development tool only; npm audit | npm audit | Accepted by owner, 28 December 2026 | Move to ESLint 10 when Next.js's lint plugins accept it |
| TR-18 | One organization reads or changes another's data | API checks plus database rules | `SeparationTests`, `RowSecurityTests` | Tested | Account names and emails have no database-level separation |
| TR-19 | Another website acts through a signed-in browser | Anti-forgery token on every change, strict cookies | `RequestForgeryTests` | Tested | None known |
| TR-20 | Stolen or reused invitation | 256-bit secret, only its hash stored, one use, 3 days, tied to one email | `SeparationTests` | Tested | Invitation files are readable by anyone using this Ubuntu account |
| TR-21 | Lost password or phone locks a person out | Recovery codes; administrators can reset their own staff; the operator can reset an only administrator | `SignInResetTests`, `PlatformTests` | Partly solved | People in several organizations, and members, cannot be reset |
| TR-22 | A clinic searches for insured people | Number and birth date both needed, same answer for both mistakes, limit on failures, active contract required | `EligibilityTests`, `CoverageSeparationTests` | Tested | A clinic with a contract can still confirm someone whose details it already has |
| TR-23 | Plan or price changed after publishing | Database refuses it for every account | `CoverageSeparationTests` | Tested | The PostgreSQL administrator could still remove the rule |
| TR-24 | Administrator takes over an account that reaches another organization | Reset refused, and checked again when the link is used | `SignInResetTests` | Tested | None known |
| TR-25 | Wrong coverage answer or amount | Pure rules, date and money tests, "unknown" when information is missing, yearly limit kept by the database | `CoverageRuleTests`, `ClaimRuleTests`, `ClaimLifeTests` | Tested | None known |
| TR-26 | Dangerous uploaded file | Type from content, virus scan, locked until clean, download only | `DocumentTests`, `ClamAvScannerTests` | Tested | New threats can pass a scan; staff open files on their own computers |
| TR-27 | Scanner broken or out of date | Any unclear answer keeps the file locked | `ClamAvScannerTests` | Tested | Uploads wait while it is off |
| TR-28 | Medical documents read from disk | Encrypted per document, owner-only files, altered files refused | `DocumentTests` | Tested | Whoever controls this Ubuntu account can reach the keys |
| TR-29 | Claim changed, skipped ahead or decided twice | Fixed steps, locks, versions, database rules | `ClaimLifeTests`, `ClaimSeparationTests` | Tested | None known |
| TR-30 | Dishonest reviewer | One reviewer per claim, a different one for appeals, not about themselves, second approval for large amounts, full history | `ClaimSeparationTests`, `SecondApprovalTests` | Tested | Two people working together; decisions just below the amount are counted for auditors, not stopped |
| TR-31 | Claim paid twice | One open payment per claim, locks, the same key for every attempt, lost answers looked up | `SettlementTests` | Tested | A real payment service would need its own proof |
| TR-32 | One officer pays alone, or a reviewer pays their own decision | Two officers, checked in C# and the database; reviewers of the claim excluded | `SettlementTests`, `SettlementSeparationTests` | Tested | Two officers working together |
| TR-33 | Ledger changed or out of balance | Entries can only be added; the database checks the balance | `SettlementSeparationTests` | Tested | The PostgreSQL administrator could still remove the rule |
| TR-34 | Pretend money mistaken for real money | Labels on every page, `SIMULATED-` references, no other payment service | `ReconciliationTests` | Tested | None known |
| TR-35 | Administrator raises the second-approval amount to avoid the check | Administrators cannot review or pay; each change is recorded with the old and new amount | `SecondApprovalTests`, `InsightTests` | Partly solved | The change needs no second person |
| TR-36 | A member sees another person's record | Prepared views for the signed-in person only; no access to the tables | `MemberPortalTests`, browser tests | Tested | None known |
| TR-37 | The wrong person is connected to an insurance record | Link tied to one record and email, once, newest only; access can be ended | `MemberPortalTests` | Tested | A mistyped email that belongs to a real person; the page asks to check it |
| TR-38 | Internal review steps leak to a member or clinic | Shown as "being reviewed"; hidden from amounts and counts too | `MemberPortalTests`, `InsightTests` | Tested | Response times are not studied |
| TR-39 | Platform operator reads private data | Totals only, no emergency access, refused by API and database | `PlatformTests`, browser tests | Tested | Whoever controls the server and database can still read them |
| TR-40 | A suspended organization keeps working | Checked on every request, in the API and the database | `PlatformTests` | Tested | None known |
| TR-41 | A false request to reset an only administrator | Link goes only to that person's own address; recorded | `PlatformTests` | Tested | Whoever controls that mailbox gains the account; the operator must check the request |
| TR-42 | A wrong clock changes the order of a claim's history | Steps are numbered | `MemberPortalTests` | Tested | The activity record is still sorted by time |
| TR-43 | A hostile document attacks the reader | Virus scan first; own process with limits; sealed container | `test_reader.py`, `test-ai-service.sh` | Tested | An unknown fault in the PDF library or in Docker itself |
| TR-44 | The reader sends documents away | No internet, no name lookups, no database | `test-ai-service.sh` | Tested | None known |
| TR-45 | A reader that was taken over sends false values | Every value checked, with page and words; people compare | `HttpDocumentReaderTests` | Partly solved | Well-formed false values and invented words cannot be recognized |
| TR-46 | The computer decides a claim | Worker without table rights; learned hints always weak | `ClaimCheckTests` | Tested | A reviewer may trust hints too much |
| TR-47 | Orders hidden in a document | Text is only compared, never followed | `test_reader.py`, live browser test | Tested | Must be tested again in Phase 08 |
| TR-48 | Hints accuse an honest person | No accusing words, reasons shown, hidden from clinics and members, answers counted | `ClaimCheckTests`, `hint-text.test.ts` | Tested | False alarms are certain; see the evaluation |
| TR-49 | Hints reveal another insurer's claims | Compared only inside one insurer and one member | `ClaimCheckTests` | Tested | The same bill at two insurers is not noticed |
| TR-50 | Results on made-up claims mistaken for real ones | Warnings in report, page and API answer | Evaluation report | Tested | Real performance is unknown |
