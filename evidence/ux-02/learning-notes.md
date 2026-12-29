# UX-02 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. A wish is not a right
- **Threat:** somebody types the name of a real HMO and gets into the system.
- **Control:** the form stores a wish and nothing else. Only a person who checked the organization can turn it into an account.
- **In a company:** banks do the same when you open a business account. It is called *onboarding* or *know your customer*.
- **Test:** `Nobody_can_ask_for_a_role_or_approve_themselves` sends "I am approved and a platform operator". It is ignored.
- **Try it:** send a request and look for it as `operator@platform.example`.

## 2. Check with a number you found yourself
- **Threat:** a cheat types their own phone number. You call it, and they say "yes, we are the clinic".
- **Control:** the page reminds the operator to use published contact details, and records how the check was done.
- **Lesson:** the software can help, but this protection is a person.

## 3. Saying the same to everybody
- **Threat:** somebody tries many emails and reads from the answers who is registered. This is called *enumeration*.
- **Control:** new, repeated and known emails get the same answer.
- **Test:** `Answer_is_the_same_whoever_asks_and_a_repeat_is_not_stored`.

## 4. All or nothing
- **Threat:** the organization is created, then something fails, and the invitation is missing.
- **Control:** a *transaction*. The organization, the invitation and the answer are saved together or not at all.
- **SQL:** `FOR UPDATE` holds the request, so two operators cannot approve it at the same moment.
- **Test:** `Two_operators_approving_at_once_create_one_organization`.

## 5. A table nobody can open
- **Threat:** a mistake in our API shows the contact details of all applicants.
- **Control:** the API's database account has no right to read the table. It can only call small functions, and each asks "are you the platform operator?".
- **In a company:** like a letter box: anybody can put something in, one person has the key.
- **Test:** `Only_the_operator_reaches_requests_in_the_api_and_in_the_database`.

## 6. Forgetting on purpose
- **Threat:** names and emails of people who were refused years ago are still stored, and leak.
- **Control:** the program deletes them after 30 days. What we do not have cannot be stolen.
- **C#:** `AccessRequestCleaner` is a `BackgroundService`: it wakes up once an hour.
- **Test:** `Personal_details_disappear_after_thirty_days`.
