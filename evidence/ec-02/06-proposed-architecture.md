# EC-02: proposed architecture

No new program, package, port or paid service. Everything fits into the existing application, its database rules and its design system.

## Principles
1. **Extend, do not replace.** Claims, authorizations and payments keep their tables and rules.
2. **One calculation.** Every page uses `CoverageEvaluator` and `LineAllowance`. The database repeats the limits.
3. **Native and external never mix.** An external record can never become an approval, a payment or a ledger entry.
4. **Old plans calculate as before.** Each new rule is empty by default, and a test proves the same results.

## New and changed data
| Part | Change |
|---|---|
| S1 | `plan_benefits`: parent benefit, months for the money limit, counting by piece or by visit. `claim_lines`, `authorization_lines`: eye |
| S2 | New `visits`, `visit_lines`. New `claim_authorizations` instead of the single link. `insured_members`: main member and relation |
| S3 | New `external_payers`, `external_cases`, `external_approvals`, `external_events`, all owned by one clinic |
| S4 | `staff_duties`. `authorizations`: answer due, "treated without answer", withdrawn. `insurer_settings`: hours and days |
| S5 | New `quotations`, `quotation_lines` |
| S6 | New `received_payments`, owned by the clinic. Everything else is calculated |

### S1: how limits fit together
```mermaid
flowchart TD
  Y[Yearly limit of the plan] --> E[Eye care: 15,000 per year]
  E --> G[Glasses: 5,000 and 1 time in 24 months]
  E --> T[Eye tests: 2 times in 12 months]
```
- A benefit may have **one** parent. No deeper levels.
- The insurer's part counts against the service's benefit, its parent and the year. The smallest rest decides.
- Money with "months" counts by date of care, also across plan versions, exactly as pieces do today.
- "By visit" counts all pieces of that benefit on one claim as one use.

### S2: the visit
The visit only connects; it decides nothing. It holds the coverage check, services, authorizations and the claim. The claim is filled from it and then stands alone, because submitted claims are final.

**Several authorizations:** each claim line may use one authorization, and one authorization still belongs to one claim. Existing links are copied by the migration and compared.

### S3: external insurers
```mermaid
stateDiagram-v2
  [*] --> Recorded: number, person, time, way, proof
  Recorded --> Compared: a second person compared the proof
  Recorded --> Doubted: something does not fit
  Compared --> Doubted
  Doubted --> Compared
  Recorded --> Ended
  Compared --> Ended
```
There is **no state "Approved"**. The insurer's own number is stored as text and never looks like `DEMO-AUTH-…`. A code that starts like ours is refused.

### S6: money for clinics
`received_payments` says what arrived, for which claims, when and how. It is a note, not a ledger entry. "Expected" comes from the decision, or from the external record. The page shows the difference; it changes nothing.

## Interfaces to insurers
**Now:** no code. **With a real partner:** one interface in the Application layer, `IInsurerConnector`, with four questions: is this person covered, may we treat, what happened to this claim, what was paid. The rest follows rules we already use:

| Need | Already known from |
|---|---|
| Never send twice | Creation keys on claims and requests |
| Try again safely | Work lists with leases and five attempts |
| Unknown is not "no" | The three answers of the coverage check |
| Pretend partner with faults | The simulated payment service |

### Mapping to FHIR 4.0.1 (paper only)
| Ours | FHIR |
|---|---|
| Insured member, main member | Patient, RelatedPerson |
| Enrollment | Coverage |
| Coverage check, overview | CoverageEligibilityRequest, CoverageEligibilityResponse |
| Request before treatment | Claim, use *preauthorization* |
| Its decision, code, validity | ClaimResponse: outcome, `preAuthRef`, `preAuthPeriod` |
| Quotation | Claim, use *predetermination* |
| Claim, version | Claim, use *claim*, `related` |
| Eye on a line | `item.bodySite` |
| Payment | PaymentReconciliation |

Fits well: states, amounts, validity. Does not fit directly: our "set aside" amount, and "a second person is being asked", which must never leave the insurer.

## Load and size
Lists need pages instead of "newest 200" (L15). S4 introduces paging for the work list; the other lists follow the same pattern when needed. Response times are still not measured (Phase 10).

## Effect on Phase 09
The app can reuse the visit, the quotation and the member pages. Building S1 and S2 first avoids building the app's screens twice. Nothing here decides the app's sign-in (ADR-007).
