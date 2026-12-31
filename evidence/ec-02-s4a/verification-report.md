# EC-02 S4a: verification report

Date: 31 December 2026. Code tested: commit `CODE_HERE`. Result: **READY_FOR_REVIEW**. S4b, S5, S6 and Phase 09 are not authorized. All people, insurers and amounts are made up, and all money is simulated.

## Acceptance criteria
From [the EC-02 criteria](../ec-02/09-acceptance-criteria.md). Numbers 3 to 6 are about waiting times and files on requests. They belong to S4b: **NOT BUILT**.

| Criterion | Result | Evidence |
|---|---|---|
| 1. A front-desk person sees no reasons and no documents, also not with direct requests | PASS | `Every_page_is_tried_without_the_duty_and_no_reason_note_or_document_comes_out` tries every address of the program; `Database_keeps_the_duties_without_our_code` asks the database directly |
| 2. Existing clerks lose nothing when the change arrives | PASS | Everybody at a clinic keeps all three duties; checked on a copy and on the local database |
| 4. List and buttons do not reveal a second reviewer (the clock follows in S4b) | PASS | `List_of_work_says_what_is_next_and_never_gives_a_second_reviewer_away` |
| 7. Work can be taken, handed back and passed on. Two people never hold the same work | PASS | `Work_is_taken_once_passed_only_to_the_right_duty_and_free_again_when_somebody_leaves` |

## The owner's decisions
| Decision | How it is met |
|---|---|
| J1 Two steps with a stop between them | Only S4a was built |
| J2 Billing sees no medical reasons and no documents | `Each_duty_opens_its_own_pages_and_no_others` |
| J3 Two-step sign-in for the insurance desk and billing | `Only_the_front_desk_may_skip_two_step_sign_in`. A new duty asks for it on the next page |
| J4 Today's staff keep all three duties | The update sets them; see Database |
| J5 New employees start at the front desk | `Duties_are_given_by_the_administrator_and_take_effect_at_once` |
| J6 Administrators may give duties to themselves | Yes, through one narrow function. The activity page shows it |
| J7 Taking work blocks nobody | The same test about work: a colleague finishes work that somebody else has |
| J8 Only the insurance desk checks outside answers | `Each_duty_opens_its_own_pages_and_no_others` |

## Tests
TESTS_HERE

## Database
Two migrations add two columns, one table and extra conditions. No accepted rule for a table was rewritten. They were rehearsed on a copy and on an empty database: both structures were identical, and the earlier contents of 12 tables were unchanged. The local database was backed up before the work and restored into a scratch database; all 65 tables were identical. DBUPDATE_HERE

## Security
- SCANS_HERE
- One threat, control and negative test for each new ability: TR-90, TR-91, TR-107 and TR-108 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, and no call to a paid language model.

## Found and fixed on the way
- **The invitation form started with "Clinic administrator".** One careless click could have given a new receptionist the most powerful role. Now nothing is chosen at the start. This was so before S4a.
- The administrator stood in the list "Change duties", where saving their own duties is refused. They now have a box of their own.
- **The operator's list of access requests could take 30 seconds,** since UX-02. For every waiting request it compared all organizations anew. The test database holds 22,000 of them. Now this work is done once: 40 requests took 0.6 seconds instead of 30.6, with exactly the same answers.
- Two older tests needed a clerk without two-step sign-in. Clerks in the tests now have all duties, so these checks moved to a front-desk person. Nothing is tested less.

## For your review
1. **The front desk sees which services a patient gets,** because it enters them. A name such as "Cataract surgery" can hint at an illness.
2. **Everybody at your clinics keeps all duties until you change them.** The update protects nobody by itself. An administrator must take away what is not needed.

## Known limits
- The three duties are fixed. A clinic cannot invent its own.
- Questions about totals need the insurance desk duty, because the totals are counted from claims.
- A person who is suspended as the last one at the insurance desk leaves the clinic without anybody who can send claims, until the administrator gives the duty to somebody.
- The list of work loads the newest 200 of each kind.
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Giving everybody all three duties is the same as before. The database only goes forward; the backup is for emergencies.
