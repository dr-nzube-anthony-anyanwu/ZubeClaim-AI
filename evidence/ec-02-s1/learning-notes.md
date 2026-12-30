# EC-02 S1 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. Count the thing, not the paper
- **Threat:** a clinic puts five pairs on one claim. If one claim is one use, the plan pays five times.
- **Control:** we count frames and lenses. One pair is one frame and two lenses, on one claim or on ten.
- **In a company:** find the smallest thing that is really given out, and count that. Papers, visits and orders can be split and joined at will.
- **Credit:** you found this. My first design counted claims.
- **Test:** `Pairs_are_counted_by_their_parts` holds 17 bundles, from "own frame" to "complete glasses and their parts".

## 2. The smallest box decides
- **Threat:** glasses fit inside the glasses limit, but all eye care together is already used up.
- **Control:** three boxes stand inside each other: glasses, all eye care, the whole year. The smallest rest decides.
- **SQL:** `limit_room` measures one box. `benefit_room` asks it twice. One function for each question means that two pages can never disagree.
- **Test:** `Nested_limits_pairs_and_money_periods_agree_with_an_independent_calculation` compares 200 random cases with a slow second calculation, written in another way.

## 3. A rename is not a reset
- **Threat:** an insurer renews the plan and calls "Glasses" now "Spectacles". Suddenly everybody can get a new pair.
- **Control:** before publishing, the system lists each limit that would start again. Going on needs a clear yes, and the yes is recorded.
- **In a company:** the most expensive mistakes are often tidy-ups. When a change can forget history, say so before it happens.
- **Test:** `Money_and_parts_run_on_across_a_renewal_and_a_new_name_must_say_what_it_continues`.

## 4. A label is not a permission
- **Threat:** somebody writes "left eye" to be paid for the same scan twice.
- **Control:** the eye explains, but it never raises a limit. An approval for the right eye does not fit the left.
- **Fairness:** both eyes and one eye together may be a mistake or may be right. The page asks a person to look, and never says "fraud".
- **Test:** `Approvals_set_parts_aside_and_the_eye_decides_what_they_fit`.

## 5. Two people at the same second
- **Threat:** two clinics each get the last frame, because both looked before either wrote.
- **Control:** decisions about one patient at one insurer take turns. PostgreSQL calls this an advisory lock.
- **Test:** `Two_clinics_at_the_same_moment_cannot_both_take_the_last_of_it`.

## 6. Say which rules are yours
Nobody told us what happens when an insurer pays half of a lens. We had to choose: the whole lens is used. ADR-036 lists such choices as **our product rules**. A choice that is written down can be corrected. A hidden one becomes "how it has always been".

## 7. C# in this part
- **Optional settings:** `BenefitRules` has a default for everything. Old plans pass nothing and behave as before.
- **Extension methods:** `eye.Overlaps(other)` reads like a sentence, although an enum cannot have methods of its own.
- **`with`:** `room with { LensesLeft = 1 }` makes a changed copy. The original stays as it was, so no other calculation is surprised.

## Try it
Follow **Glasses: one frame and two lenses** in [START-HERE.md](../../START-HERE.md).
