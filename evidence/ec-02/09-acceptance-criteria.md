# EC-02: acceptance criteria

A part is ready for your review only if **every** line passes and the common rules in [08](08-implementation-roadmap.md) are met. Amounts are made up.

## S1 – Honest optical limits
1. Plan: eye care 15,000 a year; inside it, glasses 5,000 and once in 24 months. A pair of glasses for 38,000 gives: insurer **5,000**, patient 33,000. Eye care left: **10,000**.
2. An eye test for 12,000 afterwards gives: insurer 10,000.
3. Money "per 24 months" does **not** start again when the plan is renewed after 12 months.
4. One frame and two lenses count as **one** pair, whether they are on one claim or on several, at one clinic or two. Two pairs on one claim are two pairs. *(Corrected on 30 December 2026: the first text, "one claim is one use", was wrong.)*
5. Two OCT scans, right and left eye, are two different lines and give no "same bill" warning. The same eye twice is refused on one claim, and gives a warning on two.
6. Check, overview, authorization, claim and patient page give the same numbers.
7. All existing plans calculate exactly as before.
8. Two **clinics** at the same moment: only one gets the last benefit.
9. An independent, slow calculation agrees with the database in at least 150 random cases.

## S2 – One visit
1. From "patient is here" to "claim sent", no service, price or member number is typed twice.
2. A second authorization during the visit joins the same claim.
3. One authorization can still never pay two claims, also at the same moment. Existing links are unchanged.
4. Another clinic, another insurer and the platform operator cannot see the visit.
5. A main member sees a child under 18, not a partner, and not the child after the 18th birthday.
6. A claim can still be made without a visit, as today.
7. Changing the visit never changes a claim that was sent.

## S3 – Insurers outside
1. A clinic adds an outside insurer and records an answer: number, name of the person, time, way (portal, phone, email, letter), services, amount, end date, proof.
2. The word "approved" never appears for it as ZubeClaim's own statement. The label "Recorded by your clinic" is on every page, in the list and in print.
3. The person who recorded cannot be the one who compares.
4. A number that looks like `DEMO-AUTH-…` is refused.
5. The database refuses any link from an external record to a decision, payment or ledger entry.
6. No other organization sees it, not even an insurer of the same name on ZubeClaim.
7. All work, native and external, is in one list with a clear mark.
8. Something that looks like a NIN is refused.

## S4 – Desk and clock
1. A front-desk person sees no reasons and no documents, also not with direct requests.
2. Existing clerks lose nothing when the change arrives.
3. After the set time without an answer, the request is marked for both sides. The clinic can note "treated without answer".
4. Clock, list and buttons do not reveal a second reviewer.
5. An insurer can withdraw only an unused approval, not after the day of care, and the benefit is free again.
6. A file on a request is scanned, encrypted and seen only by the insurance desk and that insurer's reviewers.
7. Work can be taken, handed back and passed on. Two people never hold the same work.

## S5 – Quotation
1. The quotation's shares equal those of the later claim, if nothing changed in between.
2. One alternative is shown beside it, patient's share first.
3. It says "Estimate, not a guarantee" and ends after 24 hours.
4. "Is this claim complete?" names each missing thing with a reason, and never stops a person from sending.

## S6 – Money
1. Unpaid claims by age add up to the total of unpaid claims, to the kobo.
2. A received payment changes no claim, decision or ledger entry.
3. If 13,000 arrives for 13,500, the page shows 500 missing, for which claim, and since when.
4. Reasons and answer times count native and external insurers separately.
5. Front-desk staff cannot open the page.

## Never, in any part
- A computer approves, refuses, changes a benefit, authorizes or pays.
- Real patients, real plans, real money, a real HMO's name in example data.
- A test switched off, a scan skipped, or a result written before it was read.
