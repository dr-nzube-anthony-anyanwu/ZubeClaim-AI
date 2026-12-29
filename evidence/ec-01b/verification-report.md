# EC-01b: verification report

Date: 29 December 2026. Code tested: commit `e3c4ffd`. Result: **ACCEPTED by the owner, 29 December 2026**. EC-01c and Phase 09 are not authorized. All people, plans and amounts are made up, and all money is simulated.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| One check shows all eye care benefits of a confirmed patient, and a claim can start from it | PASS | `BenefitOverviewTests`, browser journey |
| Overview, simple check and claim decision agree for every service | PASS | `Overview_single_check_and_claim_decision_agree_for_every_service` |
| The yearly limit counts before care | PASS | `Used_up_yearly_limit_is_said_before_care_and_a_waiting_decision_stays_secret` |
| The clinic never learns when or where a benefit was used, when it is free again, or that a decision waits | PASS | Every field is on a tested list |
| Two-step sign-in, contract, number and birth date needed; guessing and mass lookups stopped | PASS | `BenefitOverviewTests` |
| No answer without a recorded question, also without our program | PASS | `Database_answers_only_for_a_recorded_question_of_the_same_person_and_clinic` |
| The patient sees the rest, the day a benefit is free again, and which clinics asked | PASS | `Member_sees_the_rest_the_day_it_is_free_again_and_who_asked`, browser journey |
| The page can be switched off | PASS | `Wrong_people_and_wrong_details_learn_nothing` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 412 | 0 | 0 |
| Frontend code | 44 | 0 | 0 |
| Production website over HTTPS | 35 | 0 | 0 |
| Real browser (Chromium) | 22 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **555** | **0** | **0** |

Two clean builds from fresh copies, each with all five suites: 0 warnings, 0 errors, no files changed. The 16 checks of the sealed reader and the live document test passed too.

**Do the tests notice mistakes?** Seven safeguards were broken on purpose, in the test database and a throwaway copy: the question must be one's own, the contract must be active, a waiting decision stays hidden, a member sees only their own list, two-step sign-in, the hourly limit, and the yearly limit. All seven were caught. The database rules were restored and compared. Two of the faults first did not compile, so their results were thrown away and the faults repeated, with an unbroken version for comparison.

## Found and fixed during the work
**Checks before care had ignored the yearly limit** since Phase 04. A clinic could read "Covered" although nothing was left. Decisions on claims were always right.

## Database
The local database was backed up first, and the backup was restored into a scratch database: all 49 tables were identical. The two migrations were rehearsed on that copy and on an empty database; both structures were identical. Claims, decisions, checks and enrollments are unchanged.

## Security scans
All ten passed.

## For your review
1. **What is left tells a clinic that earlier care was paid.** "NGN 48,500 of 80,000" says that 31,500 was used, but not when, where or for what.
2. **The software cannot know whether the patient is in the clinic.** Every question is recorded and visible to the patient, but patients without an account do not see it.

## Known limits
- While a large decision waits for its second reviewer, the clinic's answer can be too friendly. The page always says that amounts can change.
- Wide tables scroll sideways on phones.
- The list "Who asked about my cover" shows the last 200 questions within 12 months.
- Real patient data needs a legal review of this page.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Set `BenefitOverview:Enabled` to `false`. The simple check stays. The database only goes forward; the backup is for emergencies.

## Owner acceptance
Dr. Anthony Anyanwu accepted EC-01b on 29 December 2026, including the two items under "For your review". The known limits above stay open.
