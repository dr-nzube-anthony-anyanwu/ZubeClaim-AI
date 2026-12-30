# EC-02: roadmap, phase gates and decisions

**Plan accepted by the owner on 30 December 2026.** Building is not authorized. Each part needs its own four steps, as always: plan, build, accept, next.

## Recommendation
Build **three parts, then stop and look again**:

1. **S1 – Honest optical limits.** The product promises eye care, but cannot yet express how Nigerian plans limit glasses.
2. **S2 – One visit, nothing typed twice.** The founder's daily problem, and it repairs the "one authorization per claim" limit.
3. **S3 – Insurers outside ZubeClaim.** Makes the product meaningful even if no HMO has joined.

S4 to S6 are good, but optional. Decide after S3 whether they or the Android app come first.

## The parts
| Part | Contains | From | Size | Needs |
|---|---|---|---|---|
| **S1** | Limit inside a limit, money per months, one pair counted once, which eye, a test with two clinics | EC-02c | Medium, delicate | — |
| **S2** | Visit, services taken over, several authorizations for one claim, main member and children, referral note | EC-02b, 02d | Large | S1 |
| **S3** | External insurers, approvals with proof, second person compares, one list for all | EC-02f | Medium | S2 |
| **S4** | Duties, work list, clock and warning, "treated without answer", file on a request, withdrawal, settings | EC-02a, 02d | Large. May be split: S4a clock and requests, S4b duties and list | S2 |
| **S5** | Quotation with one alternative, "is this claim complete?" by plain rules | EC-02e, 02i | Small to medium | S1, S2 |
| **S6** | Age of unpaid claims, reasons, answer times, what really arrived, differences | EC-02g | Medium | S3 |
| Later | Branches together, real connector, reading policies with AI, messages by SMS or email | EC-02a, 02h, 02i | — | Customers or partners |

"Size" compares with earlier parts: medium is like EC-01a, large is like EC-01c.

```mermaid
flowchart LR
  S1[S1 Limits] --> S2[S2 Visit] --> S3[S3 External insurers]
  S3 --> G{You decide}
  G --> P9[Phase 09 Android]
  G --> S4[S4 Desk and clock]
  G --> S5[S5 Quotation]
  G --> S6[S6 Money]
  S4 --> P9
  S5 --> P9
  S6 --> P9
  P9 --> P10[Phase 10 Hardening]
```

## Portfolio or commercial?
| Needed to show the idea well | Needed only with real customers |
|---|---|
| S1, S2, S3; then S5 or S6 | Contracts with HMOs, connectors, branches together, SMS and email |
| Honest test reports, threat tests | Lawyer, filed impact assessment, registration, security audit |
| Pretend money, made-up plans | Real payments, accounting, support, service hours |
| — | Automatic backups, hosting, monitoring (Phase 10 prepares them) |

## Every part follows the same rules
- A backup that was restored as a test; two migrations rehearsed on a copy and on an empty database.
- All earlier tests stay and pass; two clean builds, ten scans, live document test, at least eight deliberate faults.
- Browser journey, five screen widths, accessibility, pictures looked at.
- **Fictional data for testing and demonstrations:** each part adds its own example people and plans to `scripts/setup-local-db.sh`, and steps to START-HERE.md.
- No new packages, no cost, made-up data, learning notes, report, then stop.
- **Rollback:** the new rules are empty or the pages are switched off. The database goes forward only.

## Decisions for you
| # | Question | My recommendation |
|---|---|---|
| D1 | Which parts? | S1, S2, S3, then decide again |
| D2 | When does Phase 09 start? | After S3 at the earliest, so that the app shows the visit from the start |
| D3 | Do HMOs pay **different prices to different clinics** for the same optical service? You know this from work | If yes, add clinic prices to S1. If you are unsure, leave them out |
| D4 | May clinics record outside insurers? | Yes, never called "approved", always labelled, made-up data only |
| D5 | Second person compares the proof? | Yes. With one person at the clinic it stays "not compared" and blocks nothing |
| D6 | Family view | Only children under 18, linked by the insurer |
| D7 | Prescription values such as sphere and cylinder | No. They belong to clinic software |
| D8 | Duties, if S4 is built | Three duties, and two-step sign-in for insurance desk and billing |
| D9 | Clock, if S4 is built | One hour by default, set by the insurer; late requests 14 days by default |
| D10 | Words on the website | "AI-assisted", not "AI-powered": people decide and models are off by default. And do not say that all HMOs still work by phone |

**Decided by the owner, 30 December 2026:** D1, D2 and D4 to D7 as recommended. D3: build on the assumption that every clinic gets the same price; change it later if it proves wrong. D8 to D10 are open.

## Proposed changes to existing documents
Made on 30 December 2026 after the approval, except the lines marked "with each part" and the wording of D10, which is still open.

| Document | Change |
|---|---|
| PHASE-STATUS.md | New table "EC-02", with planning ACCEPTED on your word and S1 to S6 NOT_STARTED |
| docs/20 roadmap | EC-02 between the eye care upgrade and Phase 09. New dependency of Phase 09: "S3 accepted, or released by the owner" |
| ARCHITECTURE-DECISIONS.md | ADR-036 to 041, each only when its part is approved |
| CLAUDE-CODE-PROMPTS.md | One prompt per part, from [11](11-claude-code-prompts.md) |
| docs/21 threat register | TR-81 to TR-98, each with its part |
| docs/02 requirements | Parts S1 to S6 with acceptance |
| docs/01 vision | One paragraph on insurers inside and outside; "AI-assisted" |
| docs/03, 04, 07, 08, 11, 16, 17 | With each part, when the code exists |
| IMPLEMENTATION.md | Section 2 (state), 11 (L1 to L15 as open items), 12 (before Phase 09) |
| README.md | Status line only. No feature before it works |
| Accepted reports | **No change** |
