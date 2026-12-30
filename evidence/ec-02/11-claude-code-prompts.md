# EC-02: prompts for each part

Copy one prompt at a time. Each begins with **planning only**. Building needs a second message.

## Words you can use
| Step | Write |
|---|---|
| Open a part | the prompt below |
| Allow building | I approve the EC-02 S1 plan with your recommendations. Start building. |
| Accept a part | I accept EC-02 S1. You may push it. |

## Common rules (part of every prompt)
```text
Read CLAUDE.md, IMPLEMENTATION.md sections 2, 3, 10 and 11, PHASE-STATUS.md and evidence/ec-02/.
Check the code before you believe a document. Plan only: no edits, no migrations, no packages, no push.
Preserve accepted phases, the design system, tenant separation, RLS, two-step sign-in and the rule that people decide.
Made-up data and pretend money only. Never use a real HMO's name in example data.
Include fictional examples for testing and demonstrations, with steps in START-HERE.md.
Present: what changes for people, gaps, threats with a test that must fail safely, files, two migrations after a backup
restored as a test, checks, decisions with your recommendation, limits, going back. Plain English, short tables.
Stop and wait for my approval. After building: two clean builds, all tests, ten scans, live test, deliberate faults,
report and learning notes, READY_FOR_REVIEW, then stop. Never accept your own work.
```

## S1 – Honest optical limits
```text
I authorize planning of EC-02 S1 only: nested limits, money per number of months, one pair counted once, and the eye
on claim and request lines. Use evidence/ec-02/09, part S1, and draft ADR-036. Threats TR-81 to TR-83.
Every existing plan must calculate exactly as before; prove it. Plan an independent calculation, and a race between
two different clinics. Assume the same price for every clinic (decision D3). Follow the common rules.
```

## S2 – One visit
```text
I authorize planning of EC-02 S2 only: an insurance visit that connects check, authorizations and claim, services taken
over instead of typed again, several authorizations for one claim, children under 18 linked by the insurer, and an
optional referral note. Drafts ADR-037 and 038, threats TR-84 to TR-86. Show how existing links move without loss.
No medical notes and no prescription values. A claim without a visit must still work. Follow the common rules.
```

## S3 – Insurers outside ZubeClaim
```text
I authorize planning of EC-02 S3 only: clinics record outside insurers and their approvals with person, time, way and
proof; a second person compares; one list for all work. Draft ADR-039, threats TR-87 to TR-89. ZubeClaim must never call
such a record approved, and the database must refuse any link to decisions, payments or the ledger. No connection to a
real insurer. Follow the common rules.
```

## S4 – Desk and clock
```text
I authorize planning of EC-02 S4 only: clinic duties, one work list, a clock for requests, a note for treatment without
an answer, files on requests, withdrawing unused approvals, and settings for hours and days. Draft ADR-040, threats
TR-90 to TR-94. Existing clerks must lose nothing. The clock must not reveal a second reviewer. If it is too large,
propose S4a and S4b. Follow the common rules.
```

## S5 – Quotation and readiness
```text
I authorize planning of EC-02 S5 only: an optical quotation with one alternative, and a check whether a claim is
complete. Draft ADR-041, threats TR-95 and TR-96. Use the existing calculation, plain rules and no language model.
No prescription values, stock or payments by patients. Follow the common rules.
```

## S6 – Money for clinics
```text
I authorize planning of EC-02 S6 only: age of unpaid claims, reasons for refusals, answer times, payments that really
arrived, and differences. Draft ADR-041, threats TR-97 and TR-98. Received money is a note and never a ledger entry.
Native and external insurers are counted separately. No accounting and no bank connection. Follow the common rules.
```
