# Phase 06: verification report

Date: 29 December 2026. Code tested: commit `5d2b0a9`. Result: **ACCEPTED by the owner, 29 December 2026**. Phase 07 is not authorized. All people are fictional and all money is simulated.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| FR-13 Basic dashboards, limited to the own organization | PASS | `InsightTests` |
| FR-14 Members see only their own cover and claims | PASS | `MemberPortalTests`, browser tests |
| FR-15 Platform page with totals only | PASS | `PlatformTests`. Emergency access is left out by owner decision (ADR-025) |
| One complete manual claim, start to finish | PASS | Browser tests |
| Wrong roles refused by pages and API | PASS | Browser tests, `MemberPortalTests`, `PlatformTests` |
| Contrast, labels, keyboard, phone, tablet and computer | PASS | Browser tests with axe |
| No invented numbers or fake pages | PASS | Every number is counted from the database |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 223 | 0 | 0 |
| Frontend code | 24 | 0 | 0 |
| Production website over HTTPS | 23 | 0 | 0 |
| Real browser (Chromium) | 11 | 0 | 0 |
| **Total** | **281** | **0** | **0** |

Two clean builds from fresh copies, each with all four suites: 0 warnings, 0 errors, no files changed.

**An earlier attempt failed.** On commit `465c6ec` one backend test failed because the computer was overloaded and the API needed more than 20 seconds to start; the limit is now 60 seconds. One browser test failed because of a real fault in the phone layout, which was fixed. The table above is the complete repeat.

**Do the tests catch mistakes?** Seven protections were broken on purpose, in a throwaway copy and the test database: two-step sign-in for members, hidden internal steps, the hidden amount, cancelling the clinic's acceptance, only the newest invitation, who may change an organization, and the order of history. Each was caught by a failing test. The database rules were restored and compared afterwards.

## Found and fixed during the phase
1. **History order:** the computer's clock jumped back six seconds, and a question appeared before the submission. Steps are now numbered.
2. **Labels for blind users:** since Phase 02, extra words such as "Remove *report.pdf*" were not read out.
3. **Phones:** wide tables stretched the page. They now scroll in their own box, also by keyboard.
4. **Old rule for members:** the database would have let members read internal claim steps once they could sign in. No member could sign in yet, so nothing was exposed.

## Security scans
All nine passed: Gitleaks (files and history), .NET packages, npm, Semgrep, Trivy (project and both images) and the software bill of materials. Image scans report only problems that have a fix. Semgrep first reported one compatibility warning; the code was changed.

## Migrations
The local Phase 05 databases were upgraded, and a scratch database was built from nothing. The structures match, apart from the known permission added by the setup script.

## For your review
1. **A member who loses password, phone and recovery codes cannot be reset.** The insurer can end the access and invite a new email address.
2. **A mistyped email could invite the wrong person.** The link then reaches a stranger, who would see that member's record. The page warns about this, and the administrator can end the access at once.

## Known limits
- Members get no notices; they look at their page.
- The front page has no "request a demo" form, because there is no email service.
- Tested automatically in Chromium only, not Safari or Firefox.
- Accessibility tools find many problems, not all. No person using a screen reader has tested it.
- Response times (NFR-04) were not measured: **NOT RUN**.
- The second-approval amount can still be changed by one person, now with old and new values recorded (TR-35).
- Leaked-password checks (TR-02) wait, as agreed.
- CI on GitHub for this phase: **NOT RUN** until pushed.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 06 on 29 December 2026, including the two items under "For your review". The known limits above stay open.
