# EC-02 S4b learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. Silence is not a yes
- **Threat:** the hour is over, so a clinic treats it as an approval and expects money. Or a program approves "because nobody answered".
- **Control:** when the time ends, nothing changes. Both sides only see it. "Treated without an answer" is a note, and a claim still needs a person's yes.
- **In a company:** this is called *fail closed*. When something is missing, the safe answer is "not yet", never "then yes".
- **Test:** `Treated_without_an_answer_pays_nothing_until_the_insurer_says_yes`.

## 2. A clock without a clock
- **Threat:** a small program should mark late requests every minute. One night it stops, and nobody notices.
- **Control:** there is no such program. The history already says who had to act, and when. Each page calculates the time from it.
- **Example:** asked at 10:00, question at 10:40, answer at 15:00. The insurer has used 40 minutes, not five hours. It has 20 left.
- **Test:** `Clock_runs_for_the_insurer_rests_for_the_clinic_and_both_sides_see_the_same`.

## 3. A secret can leak through a side door
- **Threat:** the insurer keeps secret that a second reviewer must agree. But if the clinic's clock stopped at that moment, or an upload were suddenly refused, the clinic would know.
- **Control:** during that time everything works and looks the same for the clinic.
- **In a company:** this is a *side channel*. Attackers read what changes, not only what is written.
- **Test:** `Nothing_the_clinic_reads_changes_while_a_second_reviewer_is_asked` compares every page before and after, letter by letter.

## 4. The rule of the day it was asked
- **Threat:** an insurer is late, changes its time from 1 to 24 hours, and suddenly was never late.
- **Control:** each request keeps the hours that were valid when it was sent.
- **Test:** `Insurer_sets_its_time_for_new_requests_only`.

## 5. Two to open, two to close
- **Threat:** two reviewers approve a large amount, and one of them alone takes it back.
- **Control:** what two approved, two must take back. This is the *four-eyes principle*, in both directions.
- **Test:** `What_two_reviewers_approved_two_must_withdraw`.

## 6. Mistakes stay visible
- A wrong note is not deleted. It is marked as a mistake, and both stay. In medicine and in accounting, a history with a gap is worth less than a history with an error.

## 7. Two people at the same moment
- **Threat:** a reviewer approves while the clinic adds a file that changes everything.
- **Control:** a new file raises the version number of the request. The reviewer's page is then old, and the decision is refused until the page is loaded again. This is *optimistic concurrency*.
- **Test:** `Files_are_locked_until_scanned_and_reach_only_the_insurance_desk_and_that_insurers_reviewers`.

## 8. C# and SQL in this part
- **`record`:** `AnswerClock` holds six values and never changes after it was made. Good for answers that are only read.
- **Extra safety with `null`:** older requests have no clock. The type is `AnswerClock?`, so the compiler asks at each place: what if there is none?
- **`lead(...) OVER (ORDER BY ...)`:** SQL looks at the next line of the history. So each step knows when it ended.
- **`greatest(x, 0)`:** the time never becomes negative, even if the computer's clock jumps back.

## Try it
Follow **An insurer that takes too long** in [START-HERE.md](../../START-HERE.md).
