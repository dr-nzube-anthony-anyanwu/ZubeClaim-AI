# EC-02 S3: verification report

Date: 31 December 2026. Code tested: commit `CODE_HERE`. Result: **READY_FOR_REVIEW**. S4 to S6 and Phase 09 are not authorized. All people, insurers and amounts are made up, and all money is simulated.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| 1. A clinic adds an outside insurer and records an answer with all its facts and proof | PASS | `Telephone_answer_is_recorded_checked_by_a_colleague_doubted_and_ended_with_a_full_history`, browser journey |
| 2. Never "approved" as ZubeClaim's own words; the label is on every page and in the list | PASS | `Outside_records_have_no_way_to_decisions_payments_or_authorizations`, page text test, browser journey. The label is part of the page, so it is also on paper |
| 3. Whoever recorded cannot compare | PASS | `A_colleague_checks_and_every_way_needs_its_own_proof` |
| 4. A number like `DEMO-AUTH-…` is refused | PASS | `Our_own_codes_cannot_be_written_down_as_an_outside_answer` |
| 5. The database refuses any link to a decision, payment or ledger entry | PASS | There is no column for one; `Outside_records_have_no_way_to_decisions_payments_or_authorizations` looks at every link in the database |
| 6. No other organization sees it | PASS | `Nobody_but_the_clinic_sees_it` |
| 7. All work in one list with a clear mark | PASS | Browser journey, `all work is one list, newest first, and outside records are marked` |
| 8. What looks like a NIN is refused | PASS | `What_looks_like_a_national_number_is_refused_by_our_code_and_by_the_database` |

## The owner's decisions
| Decision | How it is met |
|---|---|
| H1 One step | Built as one part |
| H2 Made-up insurer names only | Refused by the program and by the database |
| H3 File number and initials only | No field for a name or a birth date |
| H4 A telephone answer is checked by calling back | The name and the time of the call are required |
| H5 One employee | It stays "not checked"; nothing is blocked |
| H6 All clinic staff | Yes. Only the administrator changes the list of insurers |
| H7 No editing | Facts cannot change; end and write down again |

## Tests
TESTS_HERE

## Database
Two migrations add five tables. They were rehearsed on a copy and on an empty database: both structures were identical, and the earlier contents of 12 tables were unchanged. The local database was backed up before the work and restored into a scratch database; all 60 tables were identical. DBUPDATE_HERE

## Security
- SCANS_HERE
- One threat, control and negative test for each new ability: TR-87, TR-88, TR-89 and TR-106 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, no call to a paid language model, and no connection to any insurer.

## Found and fixed on the way
- **A rehearsal looked fine although the update had failed.** Both scratch databases stopped at the same wrong table name, so they were equal. The rehearsal now also checks that the update finished.
- The protection of uploaded files is now one shared piece of code for claims and outside answers. All earlier document tests pass unchanged.

## For your review
1. **"Checked" means that a colleague says so.** ZubeClaim cannot prove it. Two dishonest colleagues can still invent an answer. The history shows both names.
2. **Free text and files can still hold private details.** Numbers with 11 digits are refused, but no program recognizes every name or every picture. The pages tell people to use made-up data only.

## Known limits
- The patient does not see these records, because they have no link to a patient's account.
- Claims to outside insurers are not sent or followed. What they pay belongs to S6.
- The list shows the newest 200 records of each kind.
- An insurer that is on ZubeClaim, but under a clearly different name, is not recognized.
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Without outside records everything works as before. The database only goes forward; the backup is for emergencies.
