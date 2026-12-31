# EC-02 S2a: verification report

Date: 30 December 2026. Code tested: commit `400a418`. Result: **ACCEPTED by the owner on 31 December 2026**, including the two review items below. S2b, S3 to S6 and Phase 09 are not authorized. All people, plans and amounts are made up, and all money is simulated.

## Acceptance criteria
From [the EC-02 criteria](../ec-02/09-acceptance-criteria.md). Number 5, about parents and children, belongs to S2b: **NOT BUILT**.

| Criterion | Result | Evidence |
|---|---|---|
| 1. From "patient is here" to "claim sent", no service, price or member number is typed twice | PASS | `From_check_to_paid_claim_nothing_is_typed_twice_and_two_authorizations_join_one_claim`, browser journey |
| 2. A second authorization during the visit joins the same claim | PASS | The same tests |
| 3. One authorization never pays two claims, also at the same moment. Existing links are unchanged | PASS | `People_at_the_same_moment_get_one_visit_and_one_claim`, `People_acting_together_cannot_take_the_same_benefit_or_authorization_twice`; 198 links copied and compared in the test database |
| 4. Another clinic, another insurer and the platform operator cannot see the visit | PASS | `Nobody_but_the_clinic_sees_a_visit`, `Database_keeps_the_rules_of_visits_and_links_without_our_code` |
| 6. A claim can still be made without a visit | PASS | All earlier claim tests and browser journeys |
| 7. Changing the visit never changes a claim that was sent | PASS | Sending ends the visit; the database refuses later changes |

## The owner's decisions
| Decision | How it is met |
|---|---|
| Two fitting approvals: the clinic chooses | `Two_authorizations_for_the_same_service_are_never_guessed_between` |
| The clinic types its own price once; no plan price is filled in | The list of services carries no prices, and a test checks that |
| Usable until 14 days after care; each new check is recorded, and the patient sees it | `Visit_can_be_used_until_the_fourteenth_day_after_care`, `Cover_is_asked_again_without_typing_and_the_patient_sees_it` |
| Referral: who and when, no medical details | `Referral_is_a_name_and_a_day_or_nothing` |
| A hidden second approval stays hidden | `Visit_does_not_show_that_a_second_reviewer_is_asked` |

## Tests
Two clean builds of the same commit, one after the other. Both gave the same result.

| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend | 525 | 0 | 0 |
| Website code | 54 | 0 | 0 |
| Built website | 35 | 0 | 0 |
| Browser, with accessibility checks | 25 | 0 | 0 |
| Python reader | 42 | 0 | 0 |
| **Total** | **681** | **0** | **0** |

Each build gave no warnings and changed no tracked file. The live test with the real virus scanner and reader passed, and so did the 16 checks that the reader is sealed off.

**Two earlier rounds did not pass completely.** Round 1 failed one backend test in the second build: the hint about the same bill twice. Round 2 failed one in the first build: the limit on access requests. A later full run failed one session test. The causes and corrections are listed below. The cause of the second one, an overloaded computer, is likely but not proven.

**Thirteen protections were broken on purpose, one at a time, and the tests noticed every one.** In one of these runs a second, unrelated test failed too: `Work_is_done_once_survives_a_crash_and_stops_after_five_failures`. It did not happen again in eight repeats, five with the normal rules and three with the same fault. A clock jump could explain it, but this is not proven.

## Database
Two migrations were rehearsed on a copy and on an empty database. Both structures were identical, and the earlier contents of 12 tables were unchanged. The local database was backed up before the work and restored into a scratch database; all 56 tables were identical. A fresh backup was made and restored in the same way before the update. The local database was then updated twice. It still has the same 33 claims. None of them had an authorization, so copying old links was proven only in the test database.

## Security
- All ten scan steps passed: secrets in files and history, .NET and npm packages, code, settings, three images and the software list.
- One threat, control and negative test for each new ability: TR-84, TR-85, TR-102 and TR-103 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, and no call to a paid language model.

## Found and fixed on the way
- **The migration tool guessed wrong.** It wanted to rename the authorization column of claims to the visit column. Old approval links would have become visit links. It was noticed by reading the file, before it ran anywhere.
- The visit page advised to send the claim while a second approval was still open. The browser journey found it.
- **The hint about the same bill twice could miss a duplicate,** since Phase 07: when an old draft was sent after a newer claim, or when the clock jumped back between two claims. Both are now noticed, and the first has its own test. A person decided every claim in any case.
- Opening a visit that was too old gave an unclear message.
- **This computer's clock jumps back 10 to 20 seconds every few minutes.** Older tests that compared times or orders too tightly were corrected. The list for checking claims now starts new work at once, whatever the clock says.
- One older test counted "too busy" as "limit reached". It now checks the limit itself.

## The failed check on GitHub
S1 failed once on GitHub, in the browser tests, and passed in the next run with the same program and tests. Its details were not visible then.

**S2a failed on GitHub too, after it was pushed (commit `400227a`),** and this time the page showed the reason. The test reloaded the patient's page before the payment request was finished. The program was right; the test went on too early. With every sent request made 1.5 seconds slower, the same failure happened here, at the same line. The tests now wait for the answer after each confirmed step. The S1 failure probably had the same cause, but that cannot be proven.

## For your review
1. **Every clinic employee sees all visits of the clinic,** as with claims today. Separate duties come with S4.
2. **A clinic can ask about cover again without the birth date** while a visit is open, up to 14 days after care. It learns only yes, no or unknown. The question is recorded, and the patient sees it.

## Known limits
- Care on another day needs a new visit.
- Services outside the plan are added on the claim, not in the visit.
- A service forgotten after sending needs another claim, as before.
- Who sent the patient is free text, so somebody could write too much there.
- An open visit that nobody closes stays in the list as "Time is over".
- "Try again" on a failed claim check starts from the current time. If the clock jumps back at that moment, the check waits some seconds longer.
- The activity page sorts by time, so a clock that jumps can put two entries in the wrong order.
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
"Start a claim" still works without visits. The database only goes forward; the backup is for emergencies.
