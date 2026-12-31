# EC-02 S4b: verification report

Date: 31 December 2026. Code tested: commit `22c9ef2`. Result: **ACCEPTED by the owner on 31 December 2026**, including the two review items below. S5, S6 and Phase 09 are not authorized. All people, insurers and amounts are made up, and all money is simulated.

## Acceptance criteria
From [the EC-02 criteria](../ec-02/09-acceptance-criteria.md), numbers 3 to 6.

| Criterion | Result | Evidence |
|---|---|---|
| 3. After the set time without an answer, both sides see it. The clinic can note "treated without an answer" | PASS | `Clock_runs_for_the_insurer_rests_for_the_clinic_and_both_sides_see_the_same`, `Treated_without_an_answer_pays_nothing_until_the_insurer_says_yes`, browser journey |
| 4. Clock, list and buttons do not reveal a second reviewer | PASS | `Nothing_the_clinic_reads_changes_while_a_second_reviewer_is_asked` compares every page before and after |
| 5. Only an unused approval can be withdrawn, not from the day of care on, and the benefit is free again | PASS | `Unused_approval_is_withdrawn_before_the_day_of_care_with_a_reason_and_the_benefit_is_free`, `Database_keeps_the_rules_of_waiting_without_our_code` |
| 6. A file on a request is scanned, encrypted and seen only by the insurance desk and that insurer's reviewers | PASS, scanned with a pretend scanner (see Known limits) | `Files_are_locked_until_scanned_and_reach_only_the_insurance_desk_and_that_insurers_reviewers` |

## The owner's decisions
| Decision | How it is met |
|---|---|
| K1 One hour, each insurer sets 1 to 24 | `Insurers_promise_one_to_24_hours_and_two_to_30_days`, `Insurer_sets_its_time_for_new_requests_only` |
| K2 The clock also runs at night and on weekends | It adds up real time and knows no holidays |
| K3 Late requests up to 14 days, 2 to 30 possible | The same test about settings; the database checks it too |
| K4 Only the insurance desk notes treatment | The front desk sees the note at the visit. `Every_page_is_tried_without_the_duty_and_no_reason_note_or_document_comes_out` |
| K5 A note is never deleted | `Database_keeps_the_rules_of_waiting_without_our_code` |
| K6 Up to five files, a safe one stays | `Files_are_locked_until_scanned_and_reach_only_the_insurance_desk_and_that_insurers_reviewers` |
| K7 The patient sees only that the time is over | `Clock_runs_for_the_insurer_rests_for_the_clinic_and_both_sides_see_the_same` |
| K8 One number for the insurer's administrator and auditor | The same test: 0% after a late answer, 50% after one more in time |

## Tests
Two complete clean builds of the same commit, one after the other, with the same result.

| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend | 578 | 0 | 0 |
| Website code | 67 | 0 | 0 |
| Built website | 41 | 0 | 0 |
| Browser, with accessibility checks | 29 | 0 | 0 |
| Python reader | 42 | 0 | 0 |
| **Total** | **757** | **0** | **0** |

Each build gave no warnings and changed no tracked file. **One browser run was interrupted:** in the second copy, 23 tests had passed when the computer went to sleep for more than three hours. After it woke up, the 24th test failed, because a sign-in ends after 30 idle minutes. That run does not count. The complete browser suite was repeated on the same copy: 29 passed. A watcher recorded the clock during the builds and the repetition: no jump except the one from the sleep. The live test with the real virus scanner and reader passed, and so did the 16 checks that the reader is sealed off.

**Sixteen protections were broken on purpose, one at a time.** The tests noticed fourteen. Two were missed, and both are noticed now:
- "Time can run backwards": the test accepted a range that was too wide, and the wrong answer fitted into it.
- "Taken back on the day of care": our program refuses earlier than the database, so the database rule itself was untested. Direct attempts were added, also for an approval in use and for treatment that was noted.

One more attempt changed nothing: when the program forgets to hide a withdrawal from the clinic, the database still hides it.

## Database
Two migrations add three tables, three columns and their rules. They were rehearsed on a copy and on an empty database: both structures were identical, and the earlier contents were unchanged. The local database was backed up before the work and again before the update; both backups were restored into a scratch database, and all 66 tables were identical. The local database was then updated twice. Its 33 claims are identical to before. Added were one made-up patient with a late request, and new invitations for made-up people who have not joined yet.

## Security
- All ten scan steps passed: secrets in files and history, .NET and npm packages, code, settings, three images and the software list.
- One threat, control and negative test for each new ability: TR-92, TR-93, TR-94 and TR-109 to TR-111 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, and no call to a paid language model.

## Found and fixed on the way
- **An old request without an answer could drop out of the list,** because only the newest 200 were loaded. Requests without an answer now always come first into the 200. Late ones stand on top for the insurer.
- After an answer, adding a sixth file said "too many files" instead of "already answered". The order of the checks was wrong.
- The page of a patient still said "1 of 1 approved" for a cancelled request. It now names only the service. This was so before S4b.

## For your review
1. **"Urgent care" is the clinic's word.** ZubeClaim cannot know whether it was urgent. The insurer sees the note and decides about the money.
2. **An approval counts from the day of the request.** If a patient is treated before the planned day, the insurer could still take the approval back. Preparing the claim draft protects it at once.

## Known limits
- Nobody gets an SMS or an email. People see it when they open the website.
- Nothing is reported to the NHIA or anybody else, and we never call the time "the law".
- Requests from before this part, and insurers outside ZubeClaim, have no clock.
- Nobody judges whether a question that paused the clock was needed. The number of pauses is shown.
- The real virus scanner was tested with claim documents. Files on requests use the same code, but were tested with a pretend scanner only.
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub: NOT RUN when this report was written. The later result is in [PHASE-STATUS.md](../../PHASE-STATUS.md).

## Going back
A request can live without a clock: the insurer's setting and the notes disturb nothing older. The database only goes forward; the backup is for emergencies.
