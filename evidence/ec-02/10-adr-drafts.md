# EC-02: drafts of decision records

**Drafts only.** They decide nothing. ADR-036, ADR-037, ADR-038, ADR-039 and ADR-040 have since been corrected, built and written into ARCHITECTURE-DECISIONS.md (the clock as ADR-042, the part of ADR-041 about estimates); their drafts below are kept as history.

## ADR-036 (first draft, replaced): Nested optical limits
- **Context:** published Nigerian plans limit glasses inside eye care, per two years, as one pair (research R4 to R7). We have one benefit per service, money per plan version, and pieces.
- **Decision:** a benefit may have one parent, an own number of months for its money, and may count by visit instead of by piece. Lines may name the eye. The smallest rest of benefit, parent and year decides.
- **Alternatives:** several benefits per service without order (which one is charged first?); free rules written by insurers (hard to test and explain); deeper levels (no published plan needs them).
- **Security:** the same database function for every limit; same lock and order as today.
- **Migration:** columns that may stay empty. Old plans calculate the same; rule version rises.
- **Risk:** the most delicate calculation of the system changes. Needs an independent check.

## ADR-037 (first draft, replaced): Insurance visit
- **Context:** check, requests and claim are not connected, and services are typed twice. A claim can use only one authorization.
- **Decision:** a visit belongs to one clinic and one insured person and connects them. The claim is filled from it once. Each claim line may use one authorization; each authorization belongs to one claim.
- **Alternatives:** let the claim be the visit (no place for work before a claim); several claims per visit (what happens today, and looks like a split bill).
- **Migration:** existing links are copied to the new table and compared before the old column is retired.
- **Not decided:** medical notes. A visit is about insurance, not about treatment.

## ADR-038 (draft, S2): Family members
- **Decision:** an insurer may link a person to a main member as child or partner. The main member sees children under 18 only. No shared limits.
- **Alternatives:** full family view (reveals an adult's care); no link (parents cannot see a child's cover).
- **Legal:** the age and consent of young people need a lawyer before real data.

## ADR-039 (draft, S3): External insurers and approvals
- **Context:** no public interface of an HMO was found. Clinics already receive approvals through portals and phones.
- **Decision:** a clinic may record an outside insurer's answer with source, time, person, way and proof. States: recorded, compared, doubted, ended. Never "approved". Separate tables without any link to decisions, payments or the ledger.
- **Alternatives:** pretend insurers on ZubeClaim, run by the clinic (the clinic would approve itself); a free text note (nothing to check); waiting for partners (the product stays unusable alone).
- **Security:** the biggest risk is an invented approval. We cannot prove that the insurer said it. We only make the claim traceable and visible as the clinic's own statement.

## ADR-040 (draft, S4): Duties and an answer clock
- **Decision:** three duties for clinic staff, beside the administrator role. The insurer sets the hours for an answer (one by default) and the days for a late request. After that time the request is marked; nothing is approved by silence.
- **Alternatives:** more fixed roles (grows with every mix); freely designed roles (nobody can test all of them); approval by silence (a computer would decide).
- **Follows:** press reports of the NHIA's rule of 2025. The original text was not read.

## ADR-041 (draft, S5 and S6): Estimates and received money
The final records are ADR-041 (estimates) and ADR-043 (received money) in [ARCHITECTURE-DECISIONS.md](../../ARCHITECTURE-DECISIONS.md).
- **Decision:** quotations and received payments are statements, not promises or ledger entries. They use the same calculation and never change a claim.
- **Alternatives:** store the quoted share as binding (wrong when the limit changes); put received money into the ledger (mixes the clinic's note with the insurer's books).

## Not proposed as records now
An interface to insurers, FHIR, reading policies with AI, and branches. Each needs a partner or a customer first.
