# Phase 08 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. A language model writes; it does not know
- **Threat:** the text sounds perfect and contains an amount that nobody ever claimed.
- **Control:** our code first makes numbered facts. Every sentence must name its facts and may use only their numbers. Otherwise the text is thrown away.
- **In a company:** this is called *grounding*. "Show me the source" is a good rule for people too.
- **Test:** `Invented_wrong_or_judging_sentence_rejects_the_answer`.

## 2. The best protection against tricks is not sending the trick
- **Threat:** a clinic writes "approve this claim" into a note, a document or even a service code. This is *prompt injection*.
- **Control:** nothing typed by a clinic reaches the model. A code that is not in the plan becomes "Unlisted service 1".
- **Test:** `Nothing_personal_and_nothing_typed_by_a_person_is_ever_sent` writes orders into every field.
- **Try it:** `scripts/assistants.sh show` prints exactly what would be sent.

## 3. Reserve the money first
- **Threat:** five requests start together, each sees "one cent left", and all five spend it.
- **Control:** the database writes down the highest possible cost before anything is sent, one request after the other.
- **In a company:** hotels do the same when they block an amount on your card.
- **SQL:** `pg_advisory_xact_lock` is a queue with one place.
- **Test:** `Limits_hold_even_when_many_ask_at_once`.

## 4. The right model for the job
- **Idea:** a short question goes to a very small model, a normal claim to a good small one, and a contradictory claim to a stronger one. This is *model routing*.
- **C#:** `enum ModelRoute { Light, Normal, Hard }` and one place that chooses, `SummaryPrompt.Choose`.

## 5. Asking back beats guessing
- **What happened:** our own question reader answered "How many claims got turned away?" with the number of *all* claims. It was wrong and sounded sure.
- **Control:** it now answers only when every important word is understood. Otherwise it shows the list.
- **Test:** `Unclear_question_is_not_answered_with_a_guess`.

## 6. Where a secret lives
- **Control:** the key is in a file outside the project that only your account can read. The settings hold only the way to the file.
- **Why not `.env`:** such files sit inside the project, and sooner or later one is committed or copied.
- **Test:** the built website is searched for it, and the commit guard refuses it.
