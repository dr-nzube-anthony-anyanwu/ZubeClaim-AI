# EC-02 S6b: verification report

Date: 1 January 2027. Code tested: commit `2463ab8`. Result: **ACCEPTED by the owner on 1 January 2027**, including the three review items below. Phase 09 is not authorized. All people, insurers and amounts are made up, and all money is simulated.

## Acceptance criteria
From [the EC-02 criteria for S6](../ec-02/09-acceptance-criteria.md), here for insurers outside ZubeClaim.

| Criterion | Result | Evidence |
|---|---|---|
| 1. Unpaid bills by age add up to the total, to the kobo | PASS | `Nothing_is_expected_without_a_bill_and_bills_by_age_add_up_to_the_kobo` |
| 2. A received payment changes no claim, decision or ledger entry | PASS. The new tables have no link to them | `Outside_records_have_no_way_to_decisions_payments_or_authorizations`, unchanged since S3, and `Database_keeps_outside_bills_and_money_unchanged_without_our_code` |
| 3. The page shows how much is missing, for which bill, and since when | PASS | `Missing_money_of_an_outside_bill_is_shown_and_mistakes_are_taken_back_in_order`, and the browser journey: 35,500 for 36,000 shows 500 missing |
| 4. Reasons and answer times count native and external insurers separately | PASS. With this part the criterion is met in full | `Outside_reasons_and_answer_times_count_only_what_was_written_down_and_still_stands`. Each kind has its own tab, and they are never added together |
| 5. Front-desk staff cannot open the page | PASS | `Only_billing_of_the_same_clinic_sees_bills_and_no_initials_or_services_leave_the_insurance_desk` |

## The owner's decisions
| Decision | How it is met |
|---|---|
| M2 Only Billing, with two-step sign-in | The same test as criterion 5, and direct questions to the database |
| M3 Age from the day of the bill | The same test as criterion 1 |
| M4 Arrived money is typed by hand | The open amount stands beside an empty field |
| M5 Notes are never changed, only taken back with a reason and a name | The database refuses everything else. A bill with noted money cannot be taken back |
| M6 No write-offs | There is no such function |
| M7 The last 12 months, with the number of cases, no ranking | The same test as criterion 4. Answers without a day are counted beside the time, not hidden |
| M8 "Bill sent" with day and amount | Without this note nothing is expected. An outside answer can also hold when the clinic asked, and why the insurer did not say yes to everything |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend | 616 | 0 | 0 |
| Website code | 76 | 0 | 0 |
| Built website | 41 | 0 | 0 |
| Browser, with accessibility checks | 32 | 0 | 0 |
| Python reader | 43 | 0 | 0 |
| **Total** | **808** | **0** | **0** |

All of this ran on commit `2463ab8`:
- Ten security scans passed.
- Two complete clean builds ran the backend, website and browser tests. All passed both times. The Python tests ran once.
- 16 protections were broken on purpose, 12 in the database and 4 in the code. The tests noticed all 16.
- The sealed reader passed its 16 checks, and the live document test passed.

## Database
Two migrations add three tables with their rules, and two optional fields for outside records. No accepted database function was changed. A backup was made and restored: all 73 tables were identical. Both migrations were rehearsed on a copy and on an empty database. Then the demo database was backed up and tested again, and updated twice in a row to show that repeating is safe. No old claim, decision, authorization, payment, member or outside record changed, and three example answers were added once.

## Security
- No scan was weakened and no finding was silenced for this part.
- One threat, control and negative test for each new ability: TR-120 to TR-123 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- Billing sees the clinic's file number, the day and the amounts. Initials, services and the person who answered stay with the insurance desk.
- No new package, no cost, and no call to a language model.

## Found and fixed on the way
- The first version put both kinds of insurers on one long page. The pictures were hard to read, so there are two tabs now.
- The word "covered" slipped into a text about outside insurers. An older test forbids it, because we cannot know that. The text changed, not the test.
- The database refused a demo bill, because no real staff member had noted it. The rule stayed, and the owner notes the bill in the guide.
- One new test expected a different refusal than the one the database gives first, and one new browser step matched two places on the page. Both tests were corrected.
- The rules for money that arrived were needed twice. They now stand in one place, and the accepted tests of S6a passed unchanged.

## For your review
1. **What is expected is the smaller of the bill and the amount the insurer named.** Both are the clinic's own words, so a mistake in them gives a wrong sum.
2. **One bill for each answer.** A clinic that sends two bills for one answer cannot write that down.
3. **As in S6a, nobody checks a note a second time, and there are no write-offs.** A missing amount stays in the list until money is noted for it.

## Known limits
- Nothing is sent to an outside insurer, and ZubeClaim cannot know what it paid.
- No bank connection, bookkeeping, tax, patient payments or download.
- The page lists at most 500 bills and answers, the oldest first, and the newest 200 notes of each kind. The sums count everything.
- Money without a matching bill stays visible in its note as "not matched".
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub passed completely on commit `fb02212`, 1 January 2027.

## Going back
The page can be removed without touching claims, payments or outside answers, because nothing reads these notes. The database only goes forward; the backup is for emergencies.

## Pictures
[The sums](pictures/sums.webp), [a bill with missing money on a phone](pictures/missing-phone.webp), [noting a bill](pictures/bill-phone.webp).
