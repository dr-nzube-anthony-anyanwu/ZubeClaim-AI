# EC-02 S4a learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. Only what the work needs
- **Threat:** the receptionist opens a claim and reads why the patient needs surgery. Nobody planned it; the page was simply open to all staff.
- **Control:** three duties. Each opens only its own part.
- **In a company:** this is called *least privilege*. Most leaks in hospitals are not attacks. They are colleagues who could look.
- **Test:** `Each_duty_opens_its_own_pages_and_no_others`.

## 2. Three doors, not one
- The address asks for the duty, then the service, then the database. If I forget one, the others still hold.
- **Hiding a menu entry is not protection.** Anybody can type an address, or ask the API without the website.
- **Test:** `Database_keeps_the_duties_without_our_code` goes past our program and asks the database directly.

## 3. Add a condition, do not rewrite the rule
- **Threat:** while changing 25 old rules, one gets weaker by accident.
- **Control:** PostgreSQL has *restrictive* rules. They add a condition on top of what already exists. All accepted rules stay as they were, word for word.
- **In a company:** the safest change to an old lock is a second lock.

## 4. A test that finds pages nobody has thought of
- **Threat:** next month a new page is added, and somebody forgets the duty.
- **Control:** one test reads the list of all addresses in the program and tries each of them as the receptionist and as the bookkeeper. It looks for words that they must never see.
- **A trick:** the test also proves that the insurance desk does find the words. Otherwise an empty clinic would pass the test too.
- **Test:** `Every_page_is_tried_without_the_duty_and_no_reason_note_or_document_comes_out`.

## 5. A change that surprises nobody
- **Threat:** on the morning after the update, nobody can send claims.
- **Control:** everybody who works at a clinic keeps all duties. The administrator then takes away what is not needed. The last person at the insurance desk cannot lose that duty.
- **But:** suspending somebody always works. If an account is stolen, safety comes first.

## 6. Helpful, never blocking
- Taking work shows who is on it. It does not lock it. If the colleague is ill, anybody with the duty can go on. In medicine, a lock that blocks care is a danger itself.

## 7. C# in this part
- **`[Flags]` enum:** 1, 2 and 4 can be added up. 1 + 4 = 5 means front desk and billing. The database reads the same number.
- **`&`:** compares two such numbers bit by bit. `5 & 4` is not zero, so billing is among them.
- **`switch` with two values:** `(kind, state) switch` picks the next step for a kind of work in a state, like a small table.

## Try it
Follow **Who sees what at a clinic** in [START-HERE.md](../../START-HERE.md).
