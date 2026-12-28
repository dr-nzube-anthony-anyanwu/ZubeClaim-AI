# Phase 04 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. A claim is a state machine
- **Idea:** a claim is always in exactly one state, and only listed steps lead to another.
- **Threat:** someone approves a claim that nobody reviewed.
- **Control:** twelve allowed steps in one table. Anything not in the table is refused.
- **C#:** `Dictionary<(ClaimState From, ClaimState To), ClaimParty>` uses a pair of values as its key.
- **Test:** `Only_the_twelve_listed_steps_exist_and_each_has_one_side` checks every possible combination.

## 2. Two people at the same moment
- **Threat:** two reviewers approve together and spend the yearly limit twice.
- **Control:** a *lock*. The second person waits until the first has finished, then sees the new situation.
- **SQL:** `SELECT ... FOR UPDATE` means "I am about to change this; everyone else, please wait".
- **In a company:** the same idea stops two cash machines paying out the same money.
- **Test:** `Reviewers_approving_together_cannot_pass_the_yearly_limit`.

## 3. Pressing the button twice
- **Threat:** a slow connection makes someone press Submit again, and the claim is sent twice.
- **Control:** *idempotency*: doing it twice has the same effect as doing it once. The browser sends a key; the same key returns the first result.
- **Test:** `Sending_twice_creates_and_submits_once` sends five requests together.

## 4. Never trust a file
- **Threat:** a harmful program is named `report.pdf`.
- **Control:** we read the first bytes. Every real PDF starts with `%PDF-`.
- **C#:** `"%PDF-"u8` is text stored directly as bytes. `ReadOnlySpan<byte>` looks at memory without copying it.
- **Fail closed:** if the scanner is off, slow or confusing, the answer is "locked", never "probably fine".
- **Test:** `Only_a_clear_answer_from_an_up_to_date_scanner_means_clean`.
- **Try it:** stop the scanner, add a document, and see it stay locked. Start the scanner and choose "Scan now".

## 5. The same rule in two places
- **Question:** why does the database repeat rules that C# already checks?
- **Answer:** *defence in depth*. If our code has a mistake, the second check still holds. `Database_refuses_shortcuts_even_without_our_code` skips our program completely.
- **Cost:** a rule change must be made in both places. For money and medical records, that is worth it.

## 6. Separation of duties
- **Threat:** one person refuses a claim and then also refuses the appeal.
- **Control:** a different reviewer must decide the appeal.
- **In a company:** auditors look for this first. Phase 05 uses it again for payments.
- **Try it:** decide a claim as reviewer one, appeal as the clinic, then try to take it as reviewer one.
