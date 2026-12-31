# EC-02 S2b: verification report

Date: 31 December 2026. Code tested: commit `4a7608a`. Result: **ACCEPTED by the owner on 31 December 2026**, including the two review items below. S3 to S6 and Phase 09 are not authorized. All people, plans and amounts are made up, and all money is simulated.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| A main member sees a child under 18 | PASS | `Verified_parent_sees_what_the_child_sees_and_nothing_mixes`, browser journey |
| Not a partner | PASS | `Administrator_cannot_link_an_adult_a_stranger_a_missing_account_or_themselves`, browser journey |
| Not the child after the 18th birthday, also when born on 29 February | PASS | `Access_ends_with_the_link_the_account_or_the_eighteenth_birthday`, `Child_turns_18_on_the_same_day_in_our_code_and_in_the_database` |

## The owner's decisions
| Decision | How it is met |
|---|---|
| G5: insured with the same insurer, with an account and two-step sign-in | Checked by the program and by the database when the link is made |
| G6: one insurer administrator verifies, and it is recorded | The link keeps the proof, the person and the time. The activity page shows linking and ending. An administrator cannot verify a link for their own account |
| G7: a parent may appeal, marked as such | `Parent_appeals_for_the_child_and_the_record_says_so` |
| Staff who are parents | `Staff_never_decide_confirm_or_pay_for_their_own_child_even_after_the_link_ended`: reviewing, second approvals, authorizations, preparing and authorizing payments |

## Tests
Three complete clean builds, one after the other. The first two tested commit `bf0db6a`. The last one tested `4a7608a`, which differs only in one improved test. All three gave the same result.

| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend | 536 | 0 | 0 |
| Website code | 57 | 0 | 0 |
| Built website | 37 | 0 | 0 |
| Browser, with accessibility checks | 26 | 0 | 0 |
| Python reader | 42 | 0 | 0 |
| **Total** | **698** | **0** | **0** |

Each build gave no warnings and changed no tracked file. The live test with the real virus scanner and reader passed, and so did the 16 checks that the reader is sealed off.

**Fourteen protections were broken on purpose, one at a time.** The tests noticed thirteen. They did not notice when the parent's own records and the child's appeared together, because the parent in the test had no cover to mix. The rule itself was right. The test was improved, and the same fault is now noticed.

Before the clean builds, one browser test failed because it counted six claims and the new journey adds a seventh. The number was corrected.

## Database
Two migrations add one table and one column. They were rehearsed on a copy and on an empty database: both structures were identical, and the earlier contents of 12 tables were unchanged. The local database was backed up before the work and restored into a scratch database; all 59 tables were identical. A fresh backup was made and restored before the update. The local database was then updated twice. Its 33 claims are identical to before, and only the made-up child and partner were added.

## Security
- All ten scan steps passed on commit `bf0db6a`, and again on the final version: secrets in files and history, .NET and npm packages, code, settings, three images and the software list.
- One threat, control and negative test for each new ability: TR-86, TR-104 and TR-105 in the [threat register](../../docs/21-THREAT-REGISTER.md).
- No new package, no cost, and no call to a paid language model.

## Found and fixed on the way
- **The link form started with somebody already chosen.** One careless click could have linked the wrong family. Now every field starts empty. Only looking at a picture of the page showed it.
- Two sentences were not quite true, such as "only the child sees it" after the birthday.
- My first version wrote the proof into the activity record. An older rule refuses such details there. The rule stayed, and the proof is kept with the link.
- A test that should show that records never mix could not show it (see Tests).

## For your review
1. **One administrator is enough to make a link** (your decision G6). A mistake or a false certificate gives a stranger access to a child's cover until somebody ends the link. It is recorded and works at once. A second person can be required later.
2. **Parents see everything about a child until the 18th birthday,** also of a 17-year-old. Whether teenagers need more privacy, and what separated parents may see, is a question for a lawyer before real data.

## Known limits
- A guardian without cover from the same insurer cannot get access.
- A child with an own account is not told who is linked.
- Staff are kept away only from children whose link was recorded. The system cannot know other relatives.
- Checked with Chromium only, and not with a screen reader.
- CI on GitHub for this work: **NOT RUN** until pushed.

## Going back
Ending a link closes access at once. Without links, everything works as before. The database only goes forward; the backup is for emergencies.
