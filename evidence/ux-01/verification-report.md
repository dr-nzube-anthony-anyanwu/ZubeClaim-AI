# UX-01: verification report

Date: 29 December 2026. Code tested: commit `24938f7`. Result: **ACCEPTED by the owner, 29 December 2026**. UX-02, EC-01 and Phase 09 are not authorized.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| Eye care brand, tagline, logo, browser icon and design system | PASS | [Pictures](pictures), docs/17 |
| Homepage with all 14 sections as real text, working tabs and phone menu | PASS | Browser tests |
| Create account explains the real process and has no form | PASS | `the home page promises nothing that is not there` |
| New sign-in pages and workspaces for all roles, with real data only | PASS | Browser tests |
| Existing journeys still work | PASS | Coverage check to payment, appeal, second reviewer, suspension, hints, summaries, questions |
| No change to rules, API, database or permissions | PASS | The commit changes no file in `backend/src` |
| Five widths, contrast, labels, keyboard | PASS | Browser tests with axe |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 361 | 0 | 0 |
| Frontend code | 33 | 0 | 0 |
| Production website over HTTPS | 33 | 0 | 0 |
| Real browser (Chromium) | 20 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **489** | **0** | **0** |

Two clean builds from fresh copies, each with all five suites: 0 warnings, 0 errors, no files changed. The 16 checks of the sealed reader and the live document test, with the real scanner and reader, passed too.

**Do the tests notice mistakes?** Two safeguards were broken on purpose in a throwaway copy: leaving the "Are you sure?" question counted as yes, and an address had the wrong written access rule. Both were caught.

## Security scans
All ten passed.

## Changed tests
| Test | Before | Now |
|---|---|---|
| System status | Home page showed API and database state | Sign-in page shows whether the service is available; the home page must not show it |
| Final steps | The browser's plain question was accepted automatically | The test reads our question and chooses the clear yes |
| Page check | Three widths, one test | Five widths, split into signed-in and public pages |
| Keyboard | Sign in was the third stop | Sign in is found with Tab, and every stop on the way must be visible |

New: public links, pictures and font from our own server, tabs, phone menus, leaving a question, claim search, signing out, and a list of all 89 API addresses with their access rules.

## Found and fixed during the work
1. "Planned" labels were stretched across the page. All tests had passed; only looking at pictures showed it.
2. Notices made the claims page too wide on phones. The browser test caught it.
3. The new sign-out button would have looked successful even after a failure.
4. One sentence claimed that AI helps people read faster. Nobody measured that, so it was removed.

## For your review
1. **"Create account" does not create an account yet.** It explains how to get an invitation. The request form is UX-02.
2. **Privacy and Terms are plain descriptions of this demonstration,** not legal documents. A lawyer must write those before any public service.

## Known limits
- Claims can be searched only within the newest 200.
- Wide tables still scroll sideways on phones.
- Tested in Chromium only. Nobody who uses a screen reader daily has tested the pages.
- Page speed was not measured: **NOT RUN**.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Revert the UX-01 commits. No data is affected.

## Owner acceptance
Dr. Anthony Anyanwu accepted UX-01 on 29 December 2026, including the two items under "For your review". The known limits above stay open.
