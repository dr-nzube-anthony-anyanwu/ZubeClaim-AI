# EC-02 S5 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. One calculation, not two
- **Threat:** the estimate says NGN 3,000, the claim says NGN 8,000. The patient is angry, and both are "right".
- **Control:** the estimate does not have its own rules. It asks the calculation of claims, only earlier.
- **In a company:** a *single source of truth*. Two copies of a rule always drift apart.
- **Test:** `Estimate_and_claim_agree_in_300_random_cases_and_never_pay_more_than_is_left`.

## 2. An estimate gives no right
- **Threat:** somebody keeps an old estimate and wants the money, although another clinic has used the benefit.
- **Control:** nothing that decides or pays can even read an estimate. A test searches all database functions for the word "quotation" and allows only four.
- **Test:** `Database_keeps_quotations_unchanged_and_away_from_others_without_our_code`.

## 3. The careful amount first
- **Threat:** a service still needs the insurer's yes. The page shows the good case, the insurer refuses, and the patient owes NGN 35,000 more.
- **Control:** the page counts the service as paid by the patient, and shows the better case beside it. A good surprise is better than a bad one.

## 4. Do not count your own reservation against yourself
- When the insurer approves, the benefit is set aside. If the estimate for the same visit subtracted it, the patient would seem to have nothing left.
- **Control:** a visit leaves out its own approvals. For every other visit they count.
- **Test:** `Without_the_insurers_yes_the_patient_pays_and_the_visits_own_approval_counts_once`.

## 5. A secret stays a secret, also in a price
- **Threat:** a large decision waits for a second reviewer. If the estimate suddenly showed less, the clinic would know.
- **Control:** it uses only what the clinic may already know. The price for this: the estimate can be too friendly for a while. The page says so.
- **Test:** `An_old_quotation_gives_no_money_and_a_waiting_second_reviewer_stays_secret`.

## 6. Help must not become a window
- **Threat:** "Is this claim complete?" compares prices with what is left. With an old draft, somebody could look into a patient's cover for months.
- **Control:** it compares amounts only while the coverage check is fresh. Each check is recorded, and the patient sees it.
- **In a company:** every convenient page is also a way to read data. Ask of each one: who could misuse it?

## 7. Fair design
- **Threat:** the expensive frame is large and green, the cheap one small and grey.
- **Control:** one component draws both, and the cheaper one for the patient stands first. Companies call the opposite a *dark pattern*.

## 8. C# in this part
- **Pure function:** `Estimate.Work` gets facts and gives amounts. It has no database and no clock, so 300 cases run in a moment.
- **`record ... with`:** makes a copy with one difference. So we calculate twice, once without and once with the insurer's yes.
- **`decimal`:** money is never `double`. Otherwise 0.1 + 0.2 is not 0.3.

## Try it
Follow **What will the patient pay?** in [START-HERE.md](../../START-HERE.md).
