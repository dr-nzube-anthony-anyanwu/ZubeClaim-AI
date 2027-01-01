# EC-02 S6a learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. "Arrived" is not "paid"
- **Threat:** the clinic notes money, and the program treats the claim as paid.
- **Control:** the insurer's payment and the clinic's note are two separate statements, in separate tables. Nothing that decides or pays can read a note.
- **In a company:** *reconciliation*. Two sides keep their own books, and the comparison finds mistakes. If one side copied the other, nothing could ever differ.
- **Test:** `Missing_money_is_shown_for_its_claim_and_a_note_changes_no_claim_decision_payment_or_ledger` takes a fingerprint of the insurer's books before and after.

## 2. Three amounts that must not be added
- "Billed", "offered" and "agreed" are different things. One big number would look impressive and be wrong.
- **Control:** three parts, each with its own total. Within a part the ages add up to the kobo.
- **Test:** `Unpaid_claims_by_age_add_up_to_the_kobo_and_each_stands_in_one_group`.
- **In a company:** this table is called an *ageing report*. Old unpaid bills are the ones most easily lost.

## 3. Written once
- **Threat:** somebody takes money and changes the note so that nothing seems to be missing.
- **Control:** a note cannot be edited or deleted, not even directly in the database. It can only be taken back, with a reason and a name.
- **Test:** `Database_keeps_the_notes_unchanged_and_away_from_others_without_our_code`.
- **Honest limit:** the first note can still be false. It is a trace, not a guarantee.

## 4. The same money twice
- **Threat:** two colleagues write down the same transfer. A missing amount then disappears.
- **Control:** a double click counts once, because each form has its own key. The same money from two people is pointed out, and a person decides.
- **C# and database:** an *advisory lock* makes the two requests wait for each other. Without it, both would look, see nothing, and both would write.
- **Test:** `The_same_money_is_noted_once_also_by_five_people_at_the_same_moment`.

## 5. Do not fill in the answer
- **Threat:** the form already shows 13,500. People press the button without looking, and the missing 500 is never found.
- **Control:** the expected amount stands beside an empty field. This is *safe design*: the easy way is also the right way.

## 6. Fair numbers about others
- **Threat:** "this insurer needs 9 days", although the clinic itself needed 7 of them to answer a question.
- **Control:** only the insurer's own time counts. The number of answers always stands beside it, and there is no ranking.
- **Test:** `Reasons_count_the_newest_decision_and_answer_times_leave_out_the_clinics_own_time`.

## 7. Least privilege, and sums first
- Only Billing opens the page. The first page has no patient at all, because most questions about money need no name.
- **Test:** `Only_billing_opens_the_page_and_every_clinic_sees_its_own_money`.

## 8. C# and SQL in this part
- **Switch expression:** `UnpaidClaims.Age` turns days into one of four ages. Its edges, 30 and 31, are tested one by one.
- **Security definer function:** Billing may not read decisions. A small database function reads them and returns only amounts.
- **Window function:** `lead(at) OVER (...)` looks at the next step of the same claim. So the database knows how long each step lasted.

## Try it
Follow **Did the insurer pay enough?** in [START-HERE.md](../../START-HERE.md).
