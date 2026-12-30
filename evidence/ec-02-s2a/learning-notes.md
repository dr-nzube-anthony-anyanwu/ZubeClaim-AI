# EC-02 S2a learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. Connect, do not merge
- **Threat:** a visit that holds everything becomes a second place where claims are decided, and the two disagree one day.
- **Control:** the visit only connects. Requests and claims keep their own rules. The claim copies from the visit once and then stands alone.
- **In a company:** a new screen that saves typing should not become a new source of truth.
- **Test:** `From_check_to_paid_claim_nothing_is_typed_twice_and_two_authorizations_join_one_claim`.

## 2. From one to many
- **Before:** a claim had one box for an authorization. Now a small table between them holds one row for each link. Databases call this a many-to-one relation.
- **Threat:** with a list, the same approval could stand on two claims.
- **Control:** a unique rule in PostgreSQL: one active link for each authorization. Two people pressing at the same second cannot get around it.
- **Test:** `People_at_the_same_moment_get_one_visit_and_one_claim`.

## 3. When unsure, ask
- **Threat:** two approvals fit the same lens. The computer picks one, and the wrong one is used up.
- **Control:** it picks only when there is exactly one. Otherwise the clinic must choose, and until then the service gets nothing.
- **Test:** `Two_authorizations_for_the_same_service_are_never_guessed_between`.

## 4. Read what a tool writes for you
- The tool that writes our database changes saw one column disappear and another appear. It guessed: "renamed". Every old approval link would have become a visit link.
- **Control:** the step was replaced by hand. It copies the links, compares both sides, and stops everything if one differs.
- **In a company:** generated code is a suggestion. Read it most carefully where data moves.

## 5. Convenience has a price
- Asking about cover again without the birth date is convenient. It could also be used to keep watching a patient.
- **Control:** only during an open visit, at most 14 days after care, recorded, limited per hour, and the patient sees it.
- **Test:** `Cover_is_asked_again_without_typing_and_the_patient_sees_it`.

## 6. Lock in the same order
- Preparing a claim touches the visit and the claim. Sending a claim touches the claim and the visit. If two people do both at once in opposite order, each waits for the other: a *deadlock*.
- **Control:** both take the claim first, then the visit.

## 7. C# in this part
- **`Zip`:** walks through two lists together, like the two sides of a zipper. The summary uses it to pair each service with its facts.
- **`internal`:** `ClaimAuthorization.Link` can be called only inside its own project. So a link can be made only by the claim, after its checks.

## Try it
Follow **One visit: type everything once** in [START-HERE.md](../../START-HERE.md).
