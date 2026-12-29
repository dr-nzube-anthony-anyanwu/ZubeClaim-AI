# EC-01a: verification report

Date: 29 December 2026. Code tested: commit `f06189b`. Result: **ACCEPTED by the owner, 29 December 2026**. EC-01b, EC-01c and Phase 09 are not authorized. All people, plans and amounts are made up, and all money is simulated.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| Benefits with a money limit, pieces per period, fixed or percent share, category and exclusions | PASS | `BenefitRuleTests`, `BenefitLimitTests`, browser journey |
| The four approved examples | PASS | `Example_1` to `Example_3`; "once in 24 months" by an independent calculation in 150 random cases |
| Nobody goes over a limit, also with six decisions at once | PASS | `Reviewers_deciding_together_cannot_use_the_same_benefit_twice` |
| Uses count across renewals and for older services sent later | PASS | `Uses_count_after_a_renewal_and_before_an_older_service` |
| Refusal, appeal, second reviewer and reversal give the benefit back | PASS | `BenefitLimitTests`, browser journey |
| Plans without benefits calculate exactly as before | PASS | 20,000 random cases against the old formula |
| The database keeps the limits without our program | PASS | `Database_keeps_the_limit_without_our_code` |
| The clinic learns no figures, dates or places, and no waiting decision | PASS | `BenefitLimitTests`, browser journey |
| Published plans stay final and can be copied | PASS | `BenefitLimitTests` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 400 | 0 | 0 |
| Frontend code | 42 | 0 | 0 |
| Production website over HTTPS | 35 | 0 | 0 |
| Real browser (Chromium) | 22 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **541** | **0** | **0** |

Two clean builds from fresh copies, each with all five suites: 0 warnings, 0 errors, no files changed. The 16 checks of the sealed reader and the live document test passed too.

**An earlier attempt failed.** On commit `ad3a17d` one summary test failed in one of two builds, and the live test could not run there. The cause is number 1 below. The table is the complete repeat.

**Do the tests notice mistakes?** Seven safeguards were broken on purpose, in the test database and a throwaway copy, on commit `ad3a17d`: the database's refusal, giving benefits back, looking before the date, hiding a waiting decision, separate claim versions, the last kobo, and adding up shared lines. All seven were caught. The database rules were restored and compared.

## Found and fixed during the work
1. **A summary could wait for no reason** when the computer's clock jumped back; here it was 20 seconds. This came from Phase 08. A test now recreates the jump.
2. **Hints rounded the insurer's part differently** from decisions, by at most one kobo. This came from Phase 07.
3. **Versions of one claim** are now calculated separately. Without that, an old version would have used up the benefit for the new one.

## Database
The local database was backed up first, and the backup was restored into a scratch database: all 47 tables were identical. The two migrations were rehearsed on that copy and on an empty database; both structures were identical. Past decisions, claims and plan services are unchanged. New: the example plan Eye Care Plus with 11 services and 5 benefits, and one enrollment for a member who had no plan.

## Security scans
All ten passed.

## For your review
1. **Claims decided before this change are not counted** for "how often", because their services had no benefit.
2. **"Used up" tells a clinic that the patient had this service before.** It does not say when, where or for how much. Without it, the clinic would get a wrong yes.

## Known limits
- While a large decision waits for its second reviewer, a clinic's coverage answer can be too friendly. The decision itself always counts everything.
- A service belongs to one benefit. Frames and lenses cannot share a sum and also have separate piece limits.
- An insurer that changes a benefit's code starts counting again.
- Clinics do not see exclusions or remaining amounts yet (EC-01b).
- The work list for reading documents can still wait after a clock jump. It catches up by itself.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Publish plans without benefits. The database only goes forward; the backup is for emergencies.

## Owner acceptance
Dr. Anthony Anyanwu accepted EC-01a on 29 December 2026, including the two items under "For your review". The known limits above stay open.
