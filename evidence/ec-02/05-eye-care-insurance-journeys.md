# EC-02: journeys and the 16 scenarios

Each scenario was compared with the code and its tests. "Works" means that an automated test covers it or its main rule. Nothing new was run or built for this document.

| Mark | Meaning |
|---|---|
| ✅ | Works today |
| 🟡 | Works with a detour |
| ❌ | Does not work |

| # | Scenario | Today | What happens, and what is missing | Part |
|---|---|---|---|---|
| 1 | Small optometry practice without an HMO unit | ✅ | One administrator can do everything. Services must be typed twice (L7) | S2 |
| 2 | Hospital with an insurance department | 🟡 | Several clerks work, but all have the same rights and there is no list per person | S4 |
| 3 | Independent clinic with several HMOs | 🟡 | Works with every insurer **on ZubeClaim**. Others cannot be recorded | S3 |
| 4 | Organization with several branches | 🟡 | Each branch can be its own organization, and one person can switch between them. No view of all together | S4, later |
| 5 | Patient without a card | ✅ | Member number and birth date are enough. The patient finds the number under **My cover**. If nobody knows it, the insurer must help, on purpose | — |
| 6 | Dependant on a family plan | 🟡 | Works as a separate member with an own number. No link to the family | S2 |
| 7 | Frame covered, lenses excluded | ✅ | Each service has its own answer. Tested as "Not covered" | — |
| 8 | Optical benefit used up | ✅ | "Used up" before care, refused in the decision, free again by date. Nested limits are missing (L2, L3) | S1 |
| 9 | Another investigation during the consultation | 🟡 | A second request works. But one claim uses only one authorization, so the clinic needs two claims, which may look like a split bill | **S2** |
| 10 | Partly approved authorization | ✅ | The claim gets at most what was agreed | — |
| 11 | Insurer does not answer | 🟡 | The clinic may treat, and a later approval covers the time since the request. No clock, no warning, no record of "one hour passed" | S4 |
| 12 | Insurer without an interface | ❌ | Not possible at all, unless the insurer uses ZubeClaim | S3 |
| 13 | Rejected claim | ✅ | Question and new version, or an appeal to another reviewer | — |
| 14 | Urgent care | ✅ | Treat first, ask within 14 days with a reason. The number of days cannot be changed | S4 |
| 15 | Insurer pays a different amount | 🟡 | The insurer's comparison finds it. The clinic cannot record what arrived | S6 |
| 16 | Two clinics want the same last benefit | ✅ | The database lets one after the other decide; only one gets it. The test uses one clinic; the lock is per patient, so it holds for two. **A test with two clinics should be added** | S1 |

**Result:** 8 work, 7 work with a detour, 1 does not work.

## The journey we want
```mermaid
flowchart TD
  A[Patient arrives] --> B{Insurer on ZubeClaim?}
  B -->|yes| C[Check cover: number and birth date]
  B -->|no| X[Record what the insurer said, who, when, how]
  C --> D[Visit opens, services prefilled]
  X --> D
  D --> E{Agreement needed?}
  E -->|yes| F[Request, with a clock]
  E -->|no| H[Care]
  F -->|answer| H
  F -->|urgent, or the hour is over| H
  H -->|doctor orders more| F
  H --> Q[Optical quotation, patient agrees]
  Q --> K[Claim prefilled from the visit]
  K --> P[Decision, payment, what really arrived]
```

## Three journeys in detail
### A. Grace and her glasses (native insurer)
1. The receptionist checks Grace's number. The visit opens and shows: eye care NGN 15,000 left this year, of which NGN 5,000 for glasses.
2. The optometrist tests her eyes. The clinic adds a frame and two lenses.
3. The quotation says: total NGN 38,000, insurer up to NGN 5,000, Grace pays NGN 33,000. A cheaper frame is shown beside it. Grace decides.
4. The claim is already filled in. Nobody types it again.

### B. A second scan during the visit
1. The insurer approved a pressure test. The doctor now needs an OCT scan of the right eye.
2. The clinic adds it to the **same visit** and asks again. The clock starts.
3. Both approvals belong to the visit and to one claim.

### C. An HMO that is not on ZubeClaim
1. The clinic opens the HMO's own portal or phones, exactly as today.
2. It records in ZubeClaim: the insurer's reference, who gave it, when, how, for which services, until when, with a screenshot or letter.
3. The page always says **"Recorded by your clinic. ZubeClaim has not confirmed this with the insurer."**
4. The clinic follows the claim and the money in the same list as all others.
