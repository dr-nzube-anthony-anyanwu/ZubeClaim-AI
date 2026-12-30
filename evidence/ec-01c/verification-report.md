# EC-01c: verification report

Date: 30 December 2026. Code tested: commit `14667d4`. Result: **ACCEPTED by the owner, 30 December 2026**. Phase 09 is not authorized. All people, plans and amounts are made up, and all money is simulated.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| Insurers choose which services need authorization; published plans stay as they are | PASS | `AuthorizationRuleTests`, browser journey |
| A clinic asks; a reviewer asks back, approves, approves part or refuses | PASS | `From_request_to_paid_claim_the_benefit_counts_exactly_once`, browser journey |
| Only a fitting authorization can be used, and only by one claim | PASS | `Only_a_fitting_authorization_can_be_linked_and_only_to_one_claim` |
| A claim gets nothing without, and never more than was agreed | PASS | `A_claim_gets_nothing_without_and_never_more_than_was_agreed` and the database test |
| The benefit is set aside, counts once, and ends by itself | PASS | `An_unused_hold_ends_by_itself_and_a_claim_sent_in_time_keeps_it` |
| People acting at the same moment cannot take the same benefit or authorization twice | PASS | `People_acting_together_cannot_take_the_same_benefit_or_authorization_twice` |
| Large amounts need two people, and the clinic and patient notice nothing before | PASS | `Large_amounts_need_a_second_person_and_the_clinic_sees_nothing_until_then` |
| After a refusal another reviewer decides; nobody decides about themselves | PASS | `After_a_refusal_another_person_decides_and_nobody_decides_about_themselves` |
| Late requests need a reason and end after 14 days | PASS | `Late_and_invalid_requests` |
| The database keeps the main rules without our program, and organizations stay apart | PASS | `Database_keeps_every_rule_without_our_code` |
| The patient follows a request without staff names or the clinic's reason | PASS | Browser journey |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 443 | 0 | 0 |
| Frontend code | 48 | 0 | 0 |
| Production website over HTTPS | 35 | 0 | 0 |
| Real browser (Chromium) | 23 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **591** | **0** | **0** |

Two clean builds from fresh copies, each with all five suites: 0 warnings, 0 errors, no files changed. The live document test passed too. The 16 checks of the sealed reader passed on the commit before, which differs only in the dates of two browser tests and in documents.

After these builds, only the demo data tool and documents changed. The tool was compiled and run twice against the local database.

**An earlier pair of clean builds did not pass.** The second one failed the new browser journey, and ten browser tests did not run. It ran two minutes after midnight: the test used the day in UTC, the system the day in Lagos. The test was corrected, and one of the new builds ran inside the same hour.

**Do the tests notice mistakes?** Twelve safeguards were broken on purpose, eight in the test database and four in a throwaway copy of the program. All twelve were caught, and an unbroken run passed. The database rules were restored and compared. One fault was first not applied because of a mistake in the script; it was repeated.

## Database
The local database was backed up twice, before the work and before the update. Each backup was restored into a scratch database; the second was compared across 12 tables and was identical. The two migrations were rehearsed on a copy and on an empty database: both structures were identical, and the data of those 12 tables was unchanged. The local database is updated and has a new example plan.

## Security scans
All ten passed.

## For your review
1. **An approval can block a benefit for weeks.** With the normal setting an unused approval sets it aside for up to 44 days, unless the clinic cancels. With the longest setting it is 104 days.
2. **An insurer with one reviewer gets stuck** after a refusal or for a large amount, until it adds another. A large request that was sent back can need a third.

## Known limits
- No attached files; questions and answers in words only.
- An insurer cannot withdraw an approval. It can still refuse the claim.
- A claim sent after the hold has ended is still authorized, but the benefit may be used up by then.
- The time an answer takes can hint at a second reviewer.
- The reason typed by a clinic can hold more medical detail than needed. Real patient data needs a legal review.
- No connection to a real HMO. Validity and rules for urgent care need an insurer and a lawyer.
- Once, during development, a database connection timed out while the computer's memory was nearly full. It did not happen again in four clean builds.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Publish plan versions without such services. The database only goes forward; the backup is for emergencies.

## Owner acceptance
Dr. Anthony Anyanwu accepted EC-01c on 30 December 2026, including the two items under "For your review". The known limits above stay open.
