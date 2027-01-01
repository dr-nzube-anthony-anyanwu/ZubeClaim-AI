# EC-02 S6a: verification report

Date: 1 January 2027. Code tested: commit `81c2e28`. Result: **ACCEPTED by the owner on 1 January 2027**, including the two review items below. S6b and Phase 09 are not authorized. All people, insurers and amounts are made up, and all money is simulated.

## Acceptance criteria
From [the EC-02 criteria](../ec-02/09-acceptance-criteria.md).

| Criterion | Result | Evidence |
|---|---|---|
| 1. Unpaid claims by age add up to the total, to the kobo | PASS, for each of the three parts. The parts are not added together, because billed, offered and agreed amounts mean different things | `Unpaid_claims_by_age_add_up_to_the_kobo_and_each_stands_in_one_group` |
| 2. A received payment changes no claim, decision or ledger entry | PASS | `Missing_money_is_shown_for_its_claim_and_a_note_changes_no_claim_decision_payment_or_ledger` compares a fingerprint of the insurer's books |
| 3. If 13,000 arrives for 13,500, the page shows 500 missing, for which claim, and since when | PASS | The same test, and the browser journey |
| 4. Reasons and answer times count native and external insurers separately | **Only half.** Insurers on ZubeClaim are counted. Outside insurers are S6b | `Reasons_count_the_newest_decision_and_answer_times_leave_out_the_clinics_own_time` |
| 5. Front-desk staff cannot open the page | PASS | `Only_billing_opens_the_page_and_every_clinic_sees_its_own_money` |

## The owner's decisions
| Decision | How it is met |
|---|---|
| M1 Two steps | Only S6a is built |
| M2 Only Billing, with two-step sign-in | `Only_billing_opens_the_page_and_every_clinic_sees_its_own_money`, and direct questions to the database |
| M3 Age from the day a claim was first sent | `Age_changes_exactly_at_its_edges`, and the same test as criterion 1 |
| M4 Arrived money is typed by hand | The agreed amount stands beside an empty field |
| M5 Notes are never changed, only taken back with a reason and a name | `Database_keeps_the_notes_unchanged_and_away_from_others_without_our_code` |
| M6 No write-offs | There is no such function. A missing amount stays in the list |
| M7 The last 12 months, with the number of cases, no ranking, without the clinic's own time | The same test as criterion 4 |
| M8 "Bill sent" for outside insurers | S6b, not built |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend | 609 | 0 | 0 |
| Website code | 74 | 0 | 0 |
| Built website | 41 | 0 | 0 |
| Browser, with accessibility checks | 31 | 0 | 0 |
| Python reader | 43 | 0 | 0 |
| **Total** | **798** | **0** | **0** |

| Commit | What ran | Result |
|---|---|---|
| `8b28dc6` | Ten scans, two complete clean builds, 14 deliberate faults | 798 tests passed both times and all scans passed. **One of the 14 faults was not noticed**, see below |
| `c1c5f63`, stronger tests | Clean build with the backend and website tests, sealed reader (16 checks), live document test | All passed |
| `990137e`, two corrections to the layout | Ten scans and one complete clean build; 16 deliberate faults in the backend and database, which are the same as in `c1c5f63` | 798 tests and all scans passed, and all 16 faults were noticed |
| `81c2e28`, one style rule | The website built again, its 74 code tests and all 31 browser tests | All passed |

The commits after `c1c5f63` change only one page and its style, so the sealed reader and the live test were not repeated. After the last one, which changes a single distance, the scans, the backend tests, the tests of the built website and the Python tests were not repeated either.

## Database
Two migrations add two tables and their rules. No accepted table or function changed. A backup was made and restored: all 71 tables were identical. Both migrations were rehearsed on a copy and on an empty database. Then the demo database was backed up again and updated, twice in a row to show that repeating is safe: no old claim, decision, authorization, payment or member changed, and one demo patient with three claims was added.

## Security
- All ten security scans passed on `990137e`. After it, one style rule changed. No scan was weakened and no finding was silenced for this part.
- One threat, control and negative test for each new ability: TR-97, TR-98 and TR-116 to TR-119 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, and no call to a language model.

## Found and fixed on the way
- **A fault that the tests did not notice.** If claims add up to more than the money, the note is refused. That rule was right, but its test used the one-letter reference "a", which is refused for being too short. The test would have passed without the rule. Each example now checks its own reason, and the database rule has its own test.
- A note could be taken back with "no" as its reason. It now needs at least five letters.
- On a phone, amounts stood outside the screen, first at the ages and then at the reasons. Both are now lists that fit.
- Two claims of one patient on the same day looked alike in the form. The label now names the billed amount too.

## For your review
1. **Nobody checks a note a second time.** A false first note is possible. It cannot be changed without a trace, and the name stays beside it.
2. **A missing amount stays in the list until money is noted for it,** because there are no write-offs. If a clinic agrees to accept less, it cannot say so yet.

## Known limits
- No bank connection, bookkeeping, tax, patient payments or download.
- The single claims page shows at most 500 claims, the oldest first, and the newest 200 notes. The sums count all claims.
- Money that belongs to no claim stays visible in its note as "not matched".
- Staff who were there before S4a have all duties, so they see this page until the clinic's administrator changes that.
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub passed completely on commit `06936b9`, 1 January 2027.

## Going back
The page can be removed without touching claims or payments, because nothing reads the notes. The database only goes forward; the backup is for emergencies.

## Pictures
[The sums](pictures/sums.webp), [the sums on a phone](pictures/sums-phone.webp), [writing down money](pictures/money-arrived.webp).
