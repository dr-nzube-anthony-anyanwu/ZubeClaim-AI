# EC-02 S3 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. Say only what you know
- **Threat:** a green "approved" beside something that a clinic typed itself. Everybody would believe it.
- **Control:** ZubeClaim says what it knows: somebody at your clinic wrote this down, and a colleague did or did not check it. "Checked" is blue. Only a real decision here is green.
- **In a company:** a system should show where a fact comes from. Auditors call this *provenance*.
- **Test:** `no text about an outside answer sounds like an approval of ZubeClaim, and none is green`.

## 2. Four eyes
- **Threat:** one person invents an answer.
- **Control:** whoever wrote it down cannot check it, and neither can whoever added the document. Otherwise somebody could add a forged letter and then "compare" with it.
- **Test:** `A_colleague_checks_and_every_way_needs_its_own_proof`.

## 3. Do not edit, end
- **Threat:** an amount changes quietly after the check.
- **Control:** facts have no edit button, and the database has no permission for it. A mistake is ended with a reason and written down again.
- **In a company:** bookkeepers never erase a line. They write a second one that corrects it.
- **Test:** `Database_keeps_the_rules_without_our_code`.

## 4. The back door you open yourself
- **Threat:** an insurer on ZubeClaim says no. The clinic adds the same insurer as "outside" and writes down a yes.
- **Control:** an insurer with a contract cannot be outside, whatever the spelling. This applies also later, when an insurer joins.
- **A detail:** a clinic without that contract gets no hint that the name exists here. A helpful message could tell too much.
- **Test:** `Only_the_administrator_keeps_the_list_and_an_insurer_on_ZubeClaim_cannot_be_outside`.

## 5. The best protection for private data is not to have it
- **Threat:** clinics type real names, phone numbers and NINs.
- **Control:** there is no field for them. Exactly 11 digits are refused in every text, by our code and by the database.
- **The limit:** a computer cannot recognize every private detail. Words and pictures can still hold some.

## 6. Two databases can be equal and both wrong
- Before an update I try it on a copy and on an empty database and compare them. Once they were equal, because the update had failed on **both**.
- **The lesson:** a check must also ask "did the work happen at all?", not only "are the two the same?". The script now does.

## 7. C# in this part
- **`record` with `with`:** `Good with { Amount = 0 }` makes a copy that differs in one value. Handy for testing one mistake at a time.
- **Shared class:** the protection of files moved into `ProtectedFiles`. Claims and outside answers now use the same code, so a repair helps both.
- **`GeneratedRegex`:** the search pattern is turned into ordinary code when we build, not each time somebody types.

## Try it
Follow **An insurer that does not use ZubeClaim** in [START-HERE.md](../../START-HERE.md).
