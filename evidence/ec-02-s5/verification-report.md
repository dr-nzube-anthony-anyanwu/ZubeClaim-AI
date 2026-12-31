# EC-02 S5: verification report

Date: 1 January 2027. Code tested: commit `d8699aa`. Result: **ACCEPTED by the owner on 1 January 2027**, including the two review items below. S6 and Phase 09 are not authorized. All people, insurers and amounts are made up, and all money is simulated.

## Acceptance criteria
From [the EC-02 criteria](../ec-02/09-acceptance-criteria.md).

| Criterion | Result | Evidence |
|---|---|---|
| 1. The quotation's shares equal those of the later claim, if nothing changed in between | PASS | `Estimate_and_claim_agree_in_300_random_cases_and_never_pay_more_than_is_left`; six visits decided through the whole program in `Quotation_and_later_decision_give_the_same_amounts_until_nothing_is_left` |
| 2. One alternative is shown beside it, patient's share first | PASS | `The_cheaper_choice_stands_first_and_the_chosen_one_becomes_the_visit`, browser journey |
| 3. It says "Estimate, not a guarantee" and ends after 24 hours | PASS | `A_quotation_ends_after_24_hours_or_with_a_change_and_takes_one_choice`, page text test |
| 4. "Is this claim complete?" names each missing thing with a reason, and never stops a person from sending | PASS, with one exception agreed as L7: an unscanned file and a missing eye already stopped a claim, and still do. So does a claim without services | `The_check_of_a_claim_names_every_gap_and_stops_nothing_new`, `Only_three_findings_stop_a_claim_and_they_did_before` |

## The owner's decisions
| Decision | How it is met |
|---|---|
| L1 Front desk and insurance desk | `Only_the_clinics_two_desks_with_two_steps_and_the_patient_see_a_quotation` |
| L2 Two-step sign-in, also at the front desk | The same test |
| L3 A service without the insurer's yes counts for the patient | `Without_the_insurers_yes_the_patient_pays_and_the_visits_own_approval_counts_once` |
| L4 One alternative at most, the cheaper one first | The database accepts two choices only |
| L5 The clinic writes down the choice | Name and time are stored. The page says that it is no signature and no contract |
| L6 The patient or a verified parent sees it, the insurer does not | The same test as L1, and direct questions to the database |
| L7 Only the existing stops remain | See criterion 4 |
| L8 No quotations for outside insurers | There is no way to make one: it needs a visit with an insurer on ZubeClaim |

## Tests
Three complete clean builds passed. The table shows the final numbers; what ran on which commit is written below it.

| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend | 591 | 0 | 0 |
| Website code | 70 | 0 | 0 |
| Built website | 41 | 0 | 0 |
| Browser, with accessibility checks | 30 | 0 | 0 |
| Python reader | 43 | 0 | 0 |
| **Total** | **775** | **0** | **0** |

| Commit | What ran | Result |
|---|---|---|
| An earlier commit | Clean build | **1 browser test failed.** The new journey sends one more claim, and an older test still expected the old number. The test was corrected |
| `602335c` | Two complete clean builds, sealed reader (16 checks), live document test, ten scans | 774 tests passed both times. **The code scan failed** on one line; the other nine scans passed |
| `24827af`, the line corrected | One complete clean build after midnight on 1 January, sealed reader, ten scans, live document test | 774 tests and all scans passed. **The live test failed**, because the pretend bills had yesterday's date |
| `d8699aa`, the date corrected | Python tests with one new test, sealed reader, live document test at 00:34, ten scans | All passed |

The backend, website and browser tests were not repeated on `d8699aa`. It changes only the tool that writes pretend bills, and one Python test. During the first two builds the clock moved twice by about half a second; no test failed because of it.

**Fourteen protections were broken on purpose, one at a time.** The tests noticed all of them, and the unbroken version passed before.

## Database
Two migrations add two tables and their rules. One accepted function changed: `active_holds` now leaves out a visit's own approvals when that visit asks. A backup was made and restored: all 69 tables were identical. Both migrations were rehearsed on a copy and on an empty database. Then the demo database was updated, twice in a row to show that repeating is safe: its claims and its approval are unchanged, and one demo patient and renewed invitations were added.

## Security
- All ten security scans passed on the final commit. No scan was weakened and no finding was silenced for this part. The sealed reader passed its 16 checks, and the live document test passed.
- One threat, control and negative test for each new ability: TR-95, TR-96 and TR-112 to TR-115 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, and no call to a language model.

## Found and fixed on the way
- The approval of a visit would have counted against its own estimate, and the patient would have seen too high a price. Found while planning the calculation; two tests cover it.
- A test said that the eye rule "is the same as in the database", but never asked the database. Now it compares all combinations.
- On a phone, the patient's column was outside the screen. It is now the first one. The check of a claim stood far from **Submit** and is now directly above it.
- The code scan did not like how the texts of the claim check were picked. The choice comes from a fixed list, so no misuse was found. It is now a plain `switch`, and the build refuses a forgotten case.
- Between midnight and 01:00 the pretend bills for trying things out had yesterday's date, because their container counts in UTC. ZubeClaim compared correctly and said "Differs". The bills now use the day in Lagos, and `test_a_pretend_bill_has_the_day_in_lagos_also_just_after_midnight` covers it.

## For your review
1. **The estimate can be too friendly.** If a large decision waits for a second reviewer, the clinic must not know, so the estimate does not count it.
2. **The patient's amount assumes that the clinic charges its full price.** ZubeClaim does not know whether a clinic gives a discount on the part that the insurer does not pay.

## Known limits
- An estimate sets no benefit aside.
- There are no prescription values, no stock list and no payments by patients.
- The estimate is in English only, and printing depends on the browser.
- A patient without an account sees it only on the clinic's screen or on paper.
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub passed completely on commit `9090519`, 1 January 2027.

## Going back
The switch `BenefitOverview:Enabled` also stops new estimates; this use of the switch has no test of its own. Claims and approvals do not depend on them. The database only goes forward; the backup is for emergencies.
