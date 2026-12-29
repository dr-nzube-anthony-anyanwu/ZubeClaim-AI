# EC-01a learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. Order matters with money
- **Threat:** two programs apply the same rules in a different order and pay different amounts.
- **Control:** always the same order: price limit, patient's share, benefit limit, yearly limit.
- **Example:** frames cost 65,000, the plan's price is 50,000, the patient pays 10%. The insurer pays 45,000. Taking 10% first would give another answer.
- **Test:** the examples you approved are `Example_1` to `Example_3`; the fourth is `Pieces_in_any_period_agree_with_an_independent_calculation`.

## 2. The last kobo
- **Threat:** 15,000 is left and the patient pays 10%. How much may be allowed? 16,666.66 leaves one kobo unused; 16,666.68 takes one too many.
- **Control:** the program divides, then checks kobo by kobo.
- **C#:** `decimal` is exact for money. `double` would be wrong somewhere after the comma.
- **Test:** `Highest_amount_that_fits_is_exact_to_the_kobo` tries 20,000 random cases and shows that one kobo more would not fit.

## 3. "Once in 24 months" is harder than it looks
- **Threat:** somebody sends the older visit later. If we only look back, both are paid.
- **Control:** every 24 months that include the date must hold, before and after. This is called a *sliding window*.
- **Test:** a second, slow and simple program calculates the same answer in 150 random cases. Two ways to the same result is a strong check.

## 4. The database does it by itself
- **Threat:** a programmer adds a new way to decide a claim and forgets to use up the benefit.
- **Control:** a *trigger*. The database records the use whenever a decision is saved, and gives it back after an appeal, a refusal or a reversal. Our program has no right to write there.
- **Test:** `Database_keeps_the_limit_without_our_code` skips our program completely.

## 5. An answer can betray a secret
- **Threat:** a large decision waits for its second reviewer. The clinic checks again, sees "used up", and knows the first reviewer said yes.
- **Control:** the clinic's answer does not count decisions that are still waiting. The price: that answer can be too friendly for a short time.
- **Lesson:** sometimes privacy and accuracy pull in different directions. Then somebody must decide, and write down why.
- **Test:** `Second_reviewer_and_reversal_give_the_benefit_back_and_a_waiting_decision_stays_secret`.

## 6. Changing rules without changing the past
- **Threat:** after an update, old plans pay other amounts than before.
- **Control:** old plans have no benefits, and for them the new rules must give the same result as the old ones.
- **Test:** `Plans_without_benefits_calculate_exactly_as_before` compares 20,000 random cases with the old formula. This is called a *regression test*.
