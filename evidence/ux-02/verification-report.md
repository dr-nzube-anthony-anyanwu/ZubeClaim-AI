# UX-02: verification report

Date: 29 December 2026. Code tested: commit `8f43fa7`; afterwards only the live test itself was corrected. Result: **ACCEPTED by the owner, 29 December 2026**. EC-01 and Phase 09 are not authorized. All people and organizations are made up.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| Clinics and insurers can request access; a request gives no rights | PASS | `AccessRequestTests`, browser journey |
| Only the platform operator reads and answers, with a recorded verification | PASS | `AccessRequestTests`, access rule list |
| Approval creates organization and invitation together, once | PASS | `Two_operators_approving_at_once_create_one_organization` |
| The same answer for new, repeated and known emails | PASS | `Answer_is_the_same_whoever_asks_and_a_repeat_is_not_stored` |
| Limits: 3 an hour per caller, 100 open; no false success | PASS | `Limits_hold_for_one_caller_and_for_all_together` |
| Personal details deleted after 30 days | PASS | `Personal_details_disappear_after_thirty_days` |
| Expired first invitation can be replaced until somebody joins | PASS | `First_invitation_can_be_sent_again_only_until_somebody_joins` |
| The form can be switched off | PASS | `Switched_off_form_stores_nothing_and_an_organization_needs_a_verification` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 377 | 0 | 0 |
| Frontend code | 38 | 0 | 0 |
| Production website over HTTPS | 35 | 0 | 0 |
| Real browser (Chromium) | 21 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **513** | **0** | **0** |

Two clean builds from fresh copies, each with all five suites: 0 warnings, 0 errors, no files changed. The 16 checks of the sealed reader passed too. The **live document test** first failed, because it still added organizations without the verification that is now required. The test was corrected, not the product, and then passed. It runs only locally, so the clean builds had not noticed.

**An earlier attempt failed.** On commit `8f6bd7b` one browser test failed in one of two builds. It led to the first two flaws below. The table is the complete repeat.

**Do the tests notice mistakes?** Seven protections were broken on purpose, in a throwaway copy and the test database: the total limit, the hourly limit, the deletion of old details, the silent handling of repeats, who may read the list, who may be invited as first administrator, and the refusal of invisible characters. All seven were caught, on commit `8f6bd7b`. The database rules were restored and compared.

## Found and fixed during the work
1. A long name without spaces could make the operator's page up to 864 pixels too wide.
2. Overlapping refreshes could show an answered request as still waiting. No data was wrong. The shared list code had this flaw since Phase 02; claim, summary, payment and platform pages were corrected too.
3. An organization whose first invitation expired was a dead end.
4. The database alone would have let the platform operator invite an administrator into an organization that already works. Only our program refused it. Now both do.

## Database
The local database was backed up first, and the backup was restored into a scratch database: all 46 tables were identical. The two migrations were rehearsed on that copy and on an empty database; both structures were identical. Afterwards the local database had the same 31 claims, 2 accounts and 8 organizations.

## Security scans
All ten passed.

## For your review
1. **The software cannot prove who somebody is.** The operator's check is the real protection, and one person decides alone.
2. **Somebody patient could fill the 100 places** and block honest requests until the operator answers them or closes the form.

## Known limits
- No email is sent. The operator must contact the applicant.
- On one computer all visitors share the limit of 3 requests an hour.
- Personal details also stay in database backups until those are deleted.
- A public launch needs a legal privacy notice at the form.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Set `AccessRequests:Enabled` to `false`. The database only goes forward; the backup is for emergencies.

## Owner acceptance
Dr. Anthony Anyanwu accepted UX-02 on 29 December 2026, including the two items under "For your review". The known limits above stay open.
