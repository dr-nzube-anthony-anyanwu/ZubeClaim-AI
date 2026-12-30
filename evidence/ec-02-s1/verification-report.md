# EC-02 S1: verification report

Date: 30 December 2026. Code tested: commit `fc3bb3b`, and `2b1fba0` with one more test. Result: **ACCEPTED by the owner, 30 December 2026**. S2 and Phase 09 are not authorized. All people, plans and amounts are made up, and all money is simulated.

## Acceptance criteria
From [the EC-02 criteria](../ec-02/09-acceptance-criteria.md). Number 4 was corrected after the owner's remark.

| Criterion | Result | Evidence |
|---|---|---|
| 1, 2. Glasses inside eye care: 5,000 of 38,000, then 10,000 of 12,000 | PASS | `Every_page_gives_the_same_numbers_for_nested_limits` |
| 3. Money "per 24 months" does not start again with a renewal | PASS | `Money_and_parts_run_on_across_a_renewal_and_a_new_name_must_say_what_it_continues` |
| 4. A pair is one frame and two lenses, over all claims and clinics | PASS | `Pairs_are_counted_by_their_parts` (17 bundles), `Parts_add_up_across_claims_and_clinics_and_come_back_with_an_appeal_and_a_reversal` |
| 5. Right and left are two lines without a warning; the same eye twice is refused or pointed out | PASS | `Possible_overlaps_ask_a_person_and_do_not_accuse`, `The_eye_changes_no_amount_and_a_repeated_line_is_refused` |
| 6. Check, overview, authorization, claim and patient page agree | PASS | `Every_page_gives_the_same_numbers_for_nested_limits`, browser journey |
| 7. Existing plans calculate exactly as before | PASS | `Plans_without_the_new_settings_calculate_exactly_as_before`: 150 random cases against the old function |
| 8. Two clinics at the same moment: one gets the last of it | PASS | `Two_clinics_at_the_same_moment_cannot_both_take_the_last_of_it` |
| 9. An independent calculation agrees | PASS | 200 random cases |

## The owner's refinements
| Refinement | How it is met |
|---|---|
| Own frame, frame only, one lens, two lens types, distance and reading, complete glasses with parts, extras, several pairs | Each is a tested case; eight of them are also in START-HERE.md with the same numbers |
| Possible double billing without an accusation; no prescription values | A marked hint asks a reviewer to look. There is no field for prescriptions |
| Partly paid uses one, paid by the patient alone uses none | Tested, and written down as our own product rule in ADR-036 |
| Which part gets the money when it is short | Top to bottom, extras last; the reviewer may divide it differently |
| Approvals, decisions, cancellations and reversals agree in number and money | `Parts_set_aside_count_until_the_approval_ends`, and the test with an appeal and a reversal |
| OD, OS, OU and "Not applicable" in plain words; overlaps in requests, approvals and claims | `Approvals_set_parts_aside_and_the_eye_decides_what_they_fit` |
| A new larger limit counts from a named day; no accidental reset; old decisions stay | The insurer must choose "new" or "continues". Publishing lists every limit that would start again |
| Exact days, leap years, ends of months, rounding | `Periods_begin_and_end_on_the_exact_day` (11 dates), `Shares_and_limits_are_exact_to_the_kobo` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 507 | 0 | 0 |
| Frontend code | 51 | 0 | 0 |
| Production website over HTTPS | 35 | 0 | 0 |
| Real browser (Chromium) | 24 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **659** | **0** | **0** |

Two clean builds from fresh copies of `fc3bb3b`, each with all five suites: 0 warnings, 0 errors, no files changed. After one test was added in `2b1fba0`, a third fresh copy passed the build and the backend, code and website tests again (507, 51 and 35). The live document test and the 16 checks of the sealed reader passed.

**Do the tests notice mistakes?** Twelve safeguards were broken on purpose, eight in the test database and four in a throwaway copy of the program. Eleven were caught at once. **One was not:** no test tried to pay a coating while the lens on the same claim is refused. The database did refuse it, but nobody would have noticed if that rule had disappeared. The case was added, and the fault is now caught. An unbroken run passed, and the database rules were restored and compared.

## Database
Two migrations were rehearsed on a copy and on an empty database. Both structures were identical, and the earlier contents of 12 tables were unchanged. Before the update of the local database, it was backed up and restored into a scratch database; all 56 tables were identical. The setup then ran twice. The three example patients show the expected numbers.

## Security
- All ten scans passed.
- Clinics, insurers and patients still see only their own data. A stranger's reviewer reads nothing of the new fields, and the API's database account cannot call the inner function or change a recorded use.
- One threat, control and negative test for each new ability: TR-81 to TR-83 and TR-99 to TR-101 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, and no call to a paid language model.

## Found and fixed on the way
- My first design counted one claim as one use. The owner corrected it before anything was built.
- On a new installation, the demo's insured member was invited for the wrong patient. This had been so since EC-01c.
- The reviewer's page repeated one long sentence beside every service.

## For your review
1. **Some rules are our own choice.** A partly paid lens counts as used, and money goes from top to bottom of the claim. An insurer must confirm this before real use.
2. **An insurer's administrator can still start a limit again on purpose.** The system warns, asks for a clear yes and records it. One person alone can do it.

## Known limits
- A renewal compares versions of the same plan only. If a person moves to another plan, earlier use counts only when the benefit has the same code or names the old one.
- A new larger limit in the middle of a year gives its full amount from its first day.
- Frame and lenses become free again on their own dates.
- Description and note are free text, so a clinic could still write a prescription there.
- Nobody knows here whether the glasses were handed over.
- One price per plan for all clinics is an unconfirmed assumption (D3).
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Publish plan versions without the new settings. The database only goes forward; the backup is for emergencies.

## Owner acceptance
Dr. Anthony Anyanwu accepted EC-02 S1 on 30 December 2026, including the two items under "For your review". The known limits above stay open.
