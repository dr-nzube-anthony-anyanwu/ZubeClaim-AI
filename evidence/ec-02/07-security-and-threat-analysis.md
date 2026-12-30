# EC-02: security and threats

The present protections stay: closed by default, two-step sign-in, tenant separation in the API and in PostgreSQL, encrypted and scanned documents, added-never-edited records, two people for money, and no decision by a computer.

## New risks
Numbers continue the register, which ends at TR-80. "Serious" means: do not accept the part without a test for it.

| ID | Risk | Protection | Test that must fail safely | Part |
|---|---|---|---|---|
| TR-81 | Nested limits are calculated differently in two places, and a benefit is paid twice | One database function counts all levels. One lock per patient, in a fixed order | Independent slow calculation; claims and requests at the same moment. **Serious** | S1 |
| TR-82 | Old plans suddenly pay more or less | New rules are empty by default | Every existing plan calculates the same | S1 |
| TR-83 | Somebody writes "left eye" to bill the same service twice | The eye never raises a limit; the same service, date and eye is marked | Same scan twice with other eyes: limit holds | S1 |
| TR-84 | A visit shows one clinic's work to another | Same row rules as claims | Reading and guessing by another clinic. **Serious** | S2 |
| TR-85 | One authorization pays several claims after the change | One authorization, one claim, kept by a unique rule | Two claims at the same moment. **Serious** | S2 |
| TR-86 | A parent sees an adult's eye care, or a stranger becomes "family" | Only the insurer links. Only children under 18. Ends at the birthday | Adult dependant, expired link, other family. **Serious** | S2 |
| TR-87 | **Invented external approval** | Never called approved. Person, time, way and proof are recorded. A second person compares | Recording without proof stays "not compared"; the same person cannot compare. **Serious** | S3 |
| TR-88 | An external record looks like an insurer's decision or enters the ledger | Own tables, no link to decisions or payments, permanent label | Database refuses the link; page text is tested. **Serious** | S3 |
| TR-89 | Clinics collect real patients' data in external records | Notice at the form; number and initials instead of full name and birth date; no NIN field | Text that looks like a NIN is refused | S3 |
| TR-90 | A front-desk person reads medical reasons | Duties checked in the API and in the database | Direct access without the duty. **Serious** | S4 |
| TR-91 | Giving duties to oneself | Only an administrator, recorded in the activity record | A clerk tries it. An administrator can still give it to themselves; this stays visible | S4 |
| TR-92 | "The hour is over" is misused to skip the insurer | It is only a note. The claim still needs a decision by a person | Claim after such a note without approval pays nothing | S4 |
| TR-93 | An insurer withdraws an approval after treatment | Only unused, and not after the recorded day of care | Withdrawal after a linked claim or visit is refused. **Serious** | S4 |
| TR-94 | The clock shows that a second reviewer is being asked | The clock shows only the time since the request | Everything the clinic can read, compared before and after. **Serious** | S4 |
| TR-95 | A quotation is taken for a promise | "Estimate, not a guarantee", date, end after 24 hours, calculated again on the claim | Old quotation after the limit was used | S5 |
| TR-96 | Staff push patients towards expensive frames | The alternative is shown beside it, with the patient's share first | Page test | S5 |
| TR-97 | "Received" is mistaken for "paid by the insurer" | Different words, tables and rights | A received payment changes no claim | S6 |
| TR-98 | Money overviews show single patients to people without need | Billing duty; totals first | Front desk is refused | S6 |

## Questions from the request
| Question | Answer |
|---|---|
| Can a clinic list an insurer's members? | No, and this must stay. No search by name. External records contain only what the clinic itself typed |
| Can staff misuse their access? | Every look at a patient's cover is recorded, and the patient sees the clinic. S4 adds duties. Two people working together remain a risk (TR-30) |
| Duplicate claims? | Hints and limits exist. With external insurers we can only compare inside one clinic |
| Wrongly set aside benefits? | S1 is the most delicate part, because it changes that calculation. It gets its own independent check |
| Integration failures? | Nothing to fail yet. Later: unknown is never "no", and nothing is sent twice |

## Privacy
- **S3 is the first part that invites real data,** because clinics know real outside insurers. The rule "made-up data only" must be on the page, not only in the manual.
- Before any real patient: data protection impact assessment filed with the Commission, registration check, contracts, a lawyer. See [01](01-product-and-industry-research.md).
- Family links are new personal data. Collect the relation only, not the reason.

## AI
No new use of a language model. "Is this claim complete?" uses fixed rules with reasons. No AI may approve, refuse, change benefits, authorize treatment or settle claims, and no part of EC-02 gives it a tool to do so.

## One finding outside EC-02
The amount that needs a second reviewer, and the days an approval lasts, can still be changed by one insurer administrator (TR-35). S4 touches the same settings. I recommend that such changes need a second person, or take effect the next day.
