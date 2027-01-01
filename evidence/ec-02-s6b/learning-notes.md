# EC-02 S6b learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. Nothing is owed without a bill
- **Threat:** the program treats an insurer's "yes" on the telephone as money that is owed. The sums look large and are wrong.
- **Control:** an answer alone counts as nothing. Only the clinic's note "bill sent", with a day and an amount, makes money expected.
- **Test:** `Nothing_is_expected_without_a_bill_and_bills_by_age_add_up_to_the_kobo`.
- **In a company:** accountants call this a *receivable*. It starts with an invoice, and not with a promise.

## 2. The smaller amount is expected
- Example: the clinic bills NGN 40,000, but the insurer named 36,000. Then 36,000 is expected. The page says both numbers, so nobody has to guess.
- **Control:** one rule in one place, `OutsideBill.Expected`.
- **Test:** `A_bill_expects_the_smaller_amount_and_stands_between_care_and_today`.

## 3. Kept apart on purpose
- **Threat:** what a clinic typed about an outside insurer slowly becomes "proof" for a real decision or payment here.
- **Control:** the new tables point only to the clinic and to its other outside records. No database function that decides or pays reads them, and they read nothing about claims.
- **Test:** the older test `Outside_records_have_no_way_to_decisions_payments_or_authorizations` was not changed and covers the new tables too. `Database_keeps_outside_bills_and_money_unchanged_without_our_code` looks in both directions.
- **In a company:** this is a *trust boundary*. Data that somebody typed and data that the other side confirmed do not mix.

## 4. Undo in the right order
- **Threat:** somebody takes a bill back although money was noted for it. The money then belongs to nothing.
- **Control:** first the note about the money is taken back, then the bill. The database insists on it too.
- **Test:** `Missing_money_of_an_outside_bill_is_shown_and_mistakes_are_taken_back_in_order`.
- **Database:** while money is noted, the bill is *locked for share*. Nobody can take it back at that very moment.

## 5. See only what the work needs
- **Threat:** billing staff read more about patients than they need.
- **Control:** billing sees the clinic's file number, the day and the amounts. Initials, services and the person who answered stay with the insurance desk.
- **Test:** `Only_billing_of_the_same_clinic_sees_bills_and_no_initials_or_services_leave_the_insurance_desk`.
- **In a company:** this is *data minimization*, which privacy laws ask for.

## 6. Say what is not known
- **Threat:** a neat number hides that half of the answers had no date.
- **Control:** beside every answer time stands how many answers have no day and were left out. A missing reason is shown as "No reason written down". Doubtful and ended records do not count.
- **Test:** `Outside_reasons_and_answer_times_count_only_what_was_written_down_and_still_stands`.

## 7. C# in this part
- **Shared rules:** money that arrived follows the same rules for both kinds of insurers. They now live once, in `MoneyNote`. A copy would sooner or later differ.
- **Optional parameters:** `OutsideFacts` got two new values with a default of `null`. Older code still compiles, and older records stay as they are.
- **Nullable types:** `Bill is null` means "no bill noted". The compiler reminds us to think of it.

## Try it
Follow **Did an outside insurer pay?** in [START-HERE.md](../../START-HERE.md).
