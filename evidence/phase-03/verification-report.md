# Phase 03: verification report

Date: 28 December 2026. Code tested: commit `cfb4798`. Result: **ACCEPTED by the owner, 28 December 2026**. Phase 04 is not authorized.

## Acceptance criteria
| Criterion (roadmap) | Result | Evidence |
|---|---|---|
| FR-03 Plans, versions, prices, enrollment; repeatable coverage check | PASS | `CoverageRuleTests`, `EligibilityTests` |
| FR-04 Only contracted providers reach an insurer's data | PASS | `EligibilityTests`, `CoverageSeparationTests` |
| FR-05 Provider receives only the minimum | PASS | Exact list of returned fields is tested |
| Expired and unmatched coverage fail or are unknown | PASS | Day before, first, last and day after; wrong number; wrong birth date; unlisted service |
| Published versions cannot be changed | PASS | Refused by the API and by the database, even for the account that owns the tables |
| Migration rehearsal | PASS | Phase 02 tables with old members upgraded in a scratch database; same structure as the local one, apart from one permission added by the setup script |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 151 | 0 | 0 |
| Frontend code | 16 | 0 | 0 |
| Production website over HTTPS | 15 | 0 | 0 |
| **Total** | **182** | **0** | **0** |

Two clean builds from fresh copies: 0 warnings, 0 errors, no files changed. All local security scans passed. The PostgreSQL image exceptions accepted in Phase 01 still apply (TR-16).

**Do the tests catch mistakes?** Five faults were added on purpose to a throwaway copy: a wrong last day, separate rounding of both parts, no protection against simultaneous guesses, unrecognized date clashes, and old sessions kept after a reset. Seven tests failed, covering all five.

## Real browser
Microsoft Edge was driven through the pages by a script that filled in the forms and pressed the buttons: accept an invitation, set up two-step sign-in, create, price and publish a plan, contract a clinic, add and enroll a member, sign out, sign in as a clinic clerk and check coverage. The clinic saw "Covered. The member pays NGN 1,500.00", which is 10% of NGN 15,000. A wrong birth date gave "Cannot confirm". This also closes the browser gap noted in Phase 02.

It ran once by hand and is not part of the automatic tests. Not clicked through: the sign-in reset page and the change-password form; their API behaviour is covered by automatic tests.

## CI on GitHub
The first run, on the Phase 02 code, passed the build, all tests and all scans. The run on the Phase 03 code (commit `0d11737`) also passed.

## Known limits
- The yearly limit is stored but not checked until claims exist (Phase 04).
- An organization's only administrator, and anyone who belongs to several organizations, cannot have their sign-in reset (TR-21).
- Contracts and enrollments can be ended through the API, but there is no button for it yet.
- Passwords are not compared with leaked-password lists (TR-02).

## Problems found and fixed
- An ignore rule from the starter kit silently left the new coverage page out of Git. Only the clean build noticed.
- Existing members first received an impossible birth date during the upgrade. The migration was corrected and the database now refuses such dates.
- A database function had a parameter with the same name as a column. All parameters were renamed so they cannot be confused.

## Additions beyond the approved plan
- Demo data now includes one published plan, one contract and one enrolled member.
- A change-password form, which was missing after Phase 02.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 03 on 28 December 2026. The known limits above stay open.
