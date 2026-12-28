# Phase 04: verification report

Date: 28 and 29 December 2026. Code tested: commit `aca2812`. Result: **ACCEPTED by the owner, 29 December 2026**. Phase 05 is not authorized.

## Acceptance criteria
| Criterion (roadmap) | Result | Evidence |
|---|---|---|
| FR-06 Draft, services, attachments, submission; totals checked and submitted versions fixed | PASS | `ClaimLifeTests`, `DocumentTests` |
| FR-07 Review queue and assignment; insurer sees only its own claims; decisions need a reason | PASS | `ClaimSeparationTests`, `ClaimRuleTests` |
| FR-08 Questions, new versions and appeals, with earlier decisions kept | PASS | `ClaimLifeTests` |
| FR-10 Audit and notices without sensitive content | PASS | `ClaimLifeTests` |
| Impossible steps blocked | PASS | Every combination of states checked; database checked without our code |
| Amounts add up exactly | PASS | `ClaimRuleTests`; blueprint example reproduced |
| Scanner failure blocks opening | PASS | `DocumentTests`, `ClamAvScannerTests` |
| Claim versions preserved | PASS | `ClaimLifeTests` |
| Safe with people acting at the same moment | PASS | Creating, submitting, deciding, uploading and the yearly limit |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 189 | 0 | 0 |
| Frontend code | 19 | 0 | 0 |
| Production website over HTTPS | 17 | 0 | 0 |
| **Total** | **225** | **0** | **0** |

Two clean builds from fresh copies: 0 warnings, 0 errors, no files changed.

**Do the tests catch mistakes?** Seven protections were broken on purpose in a throwaway copy: loose reading of the scanner's answer, no check of the virus list's age, opening files before the scan, not releasing the old amount after an appeal, no encryption, no claim lock, and loose recognition of file types. Eleven tests failed, covering all seven.

## Security scans
All passed: Gitleaks (files and history), .NET packages (0 advisories), npm (0 vulnerabilities), Semgrep, Trivy (project and both images) and the software bill of materials. In one earlier run the npm check failed because the internet connection dropped; it passed when repeated.

## Real virus scanner
ClamAV 1.5.5 was started with a virus list from the same day. It passed a harmless PDF, detected the industry's harmless test virus, and checked a 10 MB file in 1.3 seconds. It used about 1 GB of memory. The automatic tests use a stand-in, so CI does not need the real scanner.

## Real browsers
Two Microsoft Edge windows, a clinic clerk and an insurer's reviewer, were driven through the pages by a script with the real scanner running: coverage check, draft claim, refused disguised file, accepted report, submission, notice, taking the claim, opening the report, question, new version, decision (insurer pays NGN 13,500.00, member pays NGN 1,500.00), appeal, and refusal of the same reviewer. No unexpected browser errors, and no personal data in the API log. This run is not part of the automatic tests.

## Migration rehearsal
A scratch copy of the Phase 03 demo data was upgraded. The structure matches the local database, apart from one permission added by the setup script.

## For your review
1. **ClamAV image: 77 findings without a Debian fix** (1 critical, 76 high), in system libraries. None can be fixed today, and they were not individually shown to be harmless. The scanner listens only on this computer, has its own network without access to the database, holds no stored documents, and runs only when started.
2. **One reviewer alone can approve any amount the plan allows.** A second approval above a chosen amount could be added in Phase 05 (TR-30).

## Known limits
- Members cannot appeal by themselves until their pages exist (Phase 06).
- No warning yet for possible duplicate claims (Phase 07).
- PDF page limits are not checked; documents are not read by the system until Phase 07.
- An uploaded file is held in memory while it is checked, up to 10 MB each and 30 uploads a minute per caller.
- CI on GitHub for this phase: **NOT RUN** until pushed.

## Additions beyond the approved plan
- Buttons to end a contract or an enrollment, carried over from Phase 03.
- Invitations for two fictional reviewers in the demo data.
- The security scan now covers every container image.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 04 on 29 December 2026, including the two items under "For your review". The known limits above stay open.
