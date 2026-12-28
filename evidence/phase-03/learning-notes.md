# Phase 03 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. Money
- **Threat:** kobo appear or disappear through rounding.
- **Control:** `decimal`, never `double`. Computers store `double` in halves, quarters and eighths, so 0.1 + 0.2 is not exactly 0.3. `decimal` stores tenths and hundredths exactly.
- **C#:** `Naira.Split` returns two values at once, called a *tuple*: `(decimal Member, decimal Insurer)`.
- **Test:** `Both_parts_always_add_up_to_the_price` tries more than 2,000 combinations.

## 2. Coverage rules
- **Threat:** a wrong yes costs the insurer money; a wrong no harms a patient.
- **Control:** a *pure function*. It receives facts and returns an answer, and touches nothing else. That makes every case easy to test.
- **C#:** `is not { } enrollment` is *pattern matching*: "if this is missing, stop; otherwise call it enrollment".
- **In a company:** auditors ask why a claim was refused two years ago. The stored rule version and fixed plan version answer that.
- **Test:** `Dates_include_the_first_and_last_day`.
- **Try it:** check the same person on the day before enrollment starts, and on the first day.

## 3. Published means final
- **Threat:** someone changes a price after a clinic relied on it.
- **Control:** a database *trigger*, a rule PostgreSQL runs on every change.
- **Why in the database too?** Our C# checks can have mistakes, and other programs may connect one day.
- **Test:** `Database_keeps_published_versions_final_even_for_the_account_that_owns_the_tables`.

## 4. Two people at the same moment
- **Threat:** two staff enroll the same person at once, and both succeed. This is called a *race condition*. It rarely shows up in ordinary testing.
- **Control:** an *exclusion constraint*: the database refuses two overlapping periods for one member.
- **C#:** `Task.WhenAll` starts several requests together, which is how the test creates the race.
- **Test:** `Two_people_enrolling_the_same_member_at_once_cannot_both_succeed`.

## 5. Asking without browsing
- **Threat:** a clinic tries many numbers to find out who is insured.
- **Control:** both details are needed, both mistakes look the same, and guessing is stopped.
- **Try it:** check a real demo member with the wrong birth date, then a made-up number. The answers match.

## 6. Resetting a colleague's sign-in
- **Threat:** a dishonest administrator resets a doctor who also works elsewhere, and takes over the account.
- **Control:** the link goes only to the person, and the reset is refused if they belong anywhere else. It is checked again when the link is used.
- **Test:** `Link_stops_working_if_the_person_joins_another_organization_first`.
