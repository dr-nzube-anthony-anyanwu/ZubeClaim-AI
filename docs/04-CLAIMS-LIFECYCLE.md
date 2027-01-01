# Claims lifecycle and rules

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## State machine
Draft -> Submitted -> UnderReview -> NeedsInformation -> Resubmitted -> UnderReview.
UnderReview -> Approved | PartiallyApproved | Denied.
Denied/PartiallyApproved -> AppealPending -> UnderReview (new decision revision).
Approved/PartiallyApproved -> SettlementPending -> Settled (simulated).
SettlementPending -> SettlementFailed -> SettlementPending (authorized retry).
UnderReview -> AwaitingSecondApproval -> Approved | PartiallyApproved, or back to UnderReview (large amounts, ADR-022).
SettlementPending or SettlementFailed -> Approved | PartiallyApproved (preparation cancelled).
Settled -> Reversed (authorized reversal, ADR-023).
Draft -> Cancelled; other cancellation/reversal is a separately authorized compensating event, not deletion.
Only insurer review staff may record decisions; required reason codes and notes. Each transition stores actor, UTC time, from/to, version, reason and correlation id. Validate expected revision for concurrency; reject invalid transitions with 409. Claim content immutable after submission, amendments create revisions. An appeal does not erase history. The member may appeal until a payment is prepared, even after the clinic accepted; that cancels the acceptance (ADR-024).
## Deterministic rules
Evaluate plan effective as of service date, enrollment, contract, benefit coverage, tariff, authorized units, waiting periods if configured, and prior usage. Rule result PASS/FAIL/UNKNOWN with rule version and evidence. Missing data -> manual review, never infer coverage. Use decimal and NGN currency, explicit rounding to 2 places, never float. Allowed amount bounded by submitted item, contractual tariff and remaining applicable benefit; copay rules versioned and configurable, no invented Nigerian tariff. Reserve benefits on approval transactionally and release on reversal. Separate submitted, approved, member share and insurer payable. Handle competing approvals with DB constraints/locking.
## Eye care benefits (EC-01a, ADR-033)
Order: price limit, member's share, benefit limit, yearly limit. A decision uses up its benefits at once; a newer decision, a second reviewer who sends it back, or a reversal gives them back. Examples, all fictional: frames for NGN 65,000 with a plan price of 50,000 and a 10% share: allowed 50,000, member 5,000, insurer 45,000. Lenses for 40,000 with 10% and 15,000 left in the benefit: allowed at most 16,666.67, member 1,666.67, insurer 15,000. A fixed share of 2,000 on 15,000: insurer 13,000. One frame in 24 months, last on 10 March 2026: again from 10 March 2028.
## Optical limits (EC-02 S1, ADR-036)
Order: price limit, member's share, frames or lenses left, benefit money, larger limit, yearly limit. One pair is one frame and two lenses, counted over all claims and clinics by date of service. Lines get the money from top to bottom, extras last; the reviewer may divide it differently. A piece that the insurer pays in part is used; a piece that the patient pays alone is not. Example, fictional: glasses up to NGN 25,000 and one pair; a frame for 20,000, two lenses for 9,000 each and a coating for 3,000. Insurer: 20,000 for the frame and 5,000 for the lenses. One frame and one lens are used, one lens is left without money, and the coating gets nothing. A new decision, a second reviewer who sends it back, or a reversal gives back frames, lenses and money together.
Dates: one pair in 24 months, last on 29 February 2024: again from 28 February 2026.
## Authorization before treatment (EC-01c, ADR-035)
Requested -> UnderReview -> Approved | PartiallyApproved | Refused, or -> NeedsInformation -> Requested. Large amounts: UnderReview -> AwaitingSecondApproval -> Approved | PartiallyApproved, or back to UnderReview. The clinic may cancel until a claim uses it. Order for a claim: price limit and agreed price, agreed pieces and amount, member's share, benefit limit, yearly limit. Example, fictional: two progressive lenses for NGN 40,000 each are requested and one is approved. The patient's share is 20%, so NGN 32,000 of the insurer's part is set aside. A claim for two gets at most one; after its decision NGN 32,000 counts as used, once.
## Waiting for the insurer (EC-02 S4b, ADR-042)
The clock runs in Requested, UnderReview and AwaitingSecondApproval, and rests in NeedsInformation. It has the insurer's hours, one by default. Example: asked at 10:00, question at 10:40, answer at 15:00. Twenty minutes are left, so the time is over at 15:20. When it is over, no state changes. "Treated without an answer" is a note beside the request: urgent at any time, no answer only when the time is over. Approved | PartiallyApproved -> Withdrawn by a reviewer, with a reason: only unused, before the day of care, and without a note about treatment. What two reviewers approved, two must withdraw.

## The visit (EC-02 S2a, ADR-037)
Open -> Sent when its claim is submitted, or -> Closed without a claim. One open visit for a patient, clinic and day. A visit can be used until 14 days after care. The claim takes services and approved authorizations from it while it is a draft; afterwards nothing in the visit can reach the claim. A claim can use several authorizations; each authorization belongs to one claim that is not cancelled.

## Money that arrived (EC-02 S6a, ADR-043)
A note is written once -> and may be taken back with a reason. It never moves a claim. Example, fictional: the insurer agreed to NGN 13,500 and says that it paid. The clinic notes 13,000: 500 is missing, for this claim, since the day the 13,000 arrived. After another 500 nothing differs.

## Bills to outside insurers (EC-02 S6b, ADR-043)
An outside answer "yes" or "yes to a part" -> the clinic notes the bill, from the day of care on -> money arrives and is noted -> nothing is open. One bill for each record. What is expected is the smaller of the bill and the amount that the insurer named. A bill is taken back only after the notes about its money. If the record of the answer ends, its bill stays. None of this touches a claim.

## Cost estimate (EC-02 S5, ADR-041)
Made from an open visit: good for now -> chosen, or ended by a change of the visit or after 24 hours. A chosen one is never changed. Example, fictional: NGN 25,000 is left for glasses. A frame for 30,000 and two lenses for 8,000: the patient pays 13,000. With a frame for 20,000 it is 3,000. If a service still needs the insurer's yes, its whole price counts for the patient, and a second amount shows the better case.

## A parent or guardian (EC-02 S2b, ADR-038)
A verified parent or guardian can appeal for a child under 18, at the same steps as an insured person. The history says "by a parent or guardian". Staff of the insurer never take, decide, confirm or pay a claim or an authorization of their own child, also after the link has ended.

## Answers of outside insurers (EC-02 S3, ADR-039)
Not a claim and not an authorization. Recorded -> Checked by a colleague, or -> Doubted; Checked -> Doubted; Doubted -> Checked; any of them -> Ended. Every step has a person, a time and, where it matters, a reason. Files can be added only before the check, or while in doubt.
## Settlement
Immutable decision amount; two distinct roles for preparation and approval; unique idempotency key by settlement obligation. Ledger entries append-only, correction by reversal; simulated payment reference and reconciliation record. Never move real money. Retry after status lookup; never duplicate a settlement on uncertain response.
## Example (fictional)
Claim NGN 20,000; allowed tariff NGN 15,000; configured member copay 10% of allowed = NGN 1,500; insurer payable NGN 13,500; NGN 5,000 disallowed subject to documented contract, not automatically member liability. Reviewer confirms and records reasons. This is test data, not a real policy.
