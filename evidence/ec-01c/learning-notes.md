# EC-01c learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. A code is a name, not a key
- **Threat:** somebody reads an authorization code over a shoulder and uses it for another patient.
- **Control:** the code opens nothing. The claim must have the same clinic, person, enrollment and a date inside the validity. The code only helps people to talk about it.
- **In a company:** ask of every number you hand out: is it a name or a secret? A booking number is a name. A password is a secret. Trouble starts when one is used as the other.
- **Test:** `Only_a_fitting_authorization_can_be_linked_and_only_to_one_claim`.

## 2. Set it aside, then replace it
- **Threat:** two approvals promise the same last pair of lenses. Or an approval and its own claim are counted twice.
- **Control:** the approval writes a *hold*. The claim's decision takes the place of the hold, in one transaction.
- **In a company:** a hotel does this with your card. It reserves an amount first and charges later, and you never pay both.
- **SQL:** one function, `active_holds`, says which holds count. Every limit asks this function, so they cannot disagree.
- **Test:** `From_request_to_paid_claim_the_benefit_counts_exactly_once`.

## 3. Nothing should depend on a clean-up
- **Threat:** the hourly job stops, and expired holds block a patient for months.
- **Control:** each calculation compares the date itself. The job only tidies.
- **In a company:** if a safety rule works only while a background job runs, it is not a rule. It is a hope.
- **Test:** `An_unused_hold_ends_by_itself_and_a_claim_sent_in_time_keeps_it` never starts the job before it checks.

## 4. A refusal can give a secret away
- **Threat:** the clinic must not know that a second reviewer is being asked. If **Cancel** worked while a request is "being reviewed" but failed in the hidden state, the error itself would tell.
- **Control:** both states look and behave the same.
- **In a company:** secrets leak through errors, counts and buttons more often than through text.
- **Test:** `Large_amounts_need_a_second_person_and_the_clinic_sees_nothing_until_then` compares everything the clinic and the patient can read, before and after.

## 5. Care comes before software
- **Threat:** a patient with an injured eye waits because a screen says "not approved yet".
- **Control:** the pages say that urgent care never waits. A clinic can ask up to 14 days later and explain why. An approval also covers treatment since the day of the request.
- **Lesson:** ask of every rule: what happens to the person when the answer comes late?

## 6. C# in this part
- **One rule for two things:** claims and requests both have services with pieces and prices. The interface `IPricedLine` describes just that, so both use the same calculation instead of a copy.
- **A record as an answer:** `AuthorizationTerm.Work` takes dates and gives dates. It needs no database and no clock, so ten small tests cover it.

## Try it
Follow **Ask before treatment** in [START-HERE.md](../../START-HERE.md).
