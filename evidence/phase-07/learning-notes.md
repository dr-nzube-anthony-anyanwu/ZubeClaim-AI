# Phase 07 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. A model can win for the wrong reason
- **What happened:** the first model beat the rules easily. A third of our honest pretend claims were physiotherapy courses, so it had learned "repeated visits are honest". That was an accident of our made-up world.
- **Control:** we threw the result away, wrote a stricter bar into Git *before* the next run, and added a second, different world.
- **Lesson:** a surprisingly good result is a reason to look closer. This is called *data leakage* or a *shortcut*, and it is the most common mistake in medical AI.
- **Try it:** read `ai-services/models/evaluation-claims.json`. Compare the two worlds.

## 2. Precision and recall
- **Recall:** of all planted patterns, how many did we find? **Precision:** of all alarms, how many were right?
- **Example:** the strong rules find about a third, but almost every alarm is right. The model finds two thirds with more false alarms.
- **Why it matters:** a tool that cries wolf is ignored after a week.

## 3. Unknown is an answer
- **Threat:** the reader misreads a scan, and a reviewer refuses an honest claim.
- **Control:** doubtful words are reported as "unclear". Before this, 16% of the values from scans were wrong; afterwards none in the same test, and 5% were missing.
- **Python:** a `@dataclass(frozen=True)` is like a C# `record`: a small, unchangeable bundle of values.
- **Test:** `test_missing_or_contradicting_values_are_never_guessed`.

## 4. Open strange files somewhere else
- **Threat:** a PDF uses a mistake in the reading library to run its own program.
- **Control:** a *sandbox*: no internet, no database, no write access, limited time and memory.
- **In a company:** email systems open attachments this way before you see them.
- **Test:** `scripts/test-ai-service.sh`. **Try it:** run it and read each line.

## 5. Work that survives a crash
- **Threat:** the computer restarts while a document is being read, and nobody ever looks again.
- **Control:** a work list in the database. A worker takes a *lease* for five minutes; if it disappears, the work becomes free again.
- **SQL:** `FOR UPDATE SKIP LOCKED` lets several workers take different items without waiting for each other.
- **C#:** `BackgroundService` runs beside the API as long as the API runs.
- **Test:** `Work_is_done_once_survives_a_crash_and_stops_after_five_failures`.

## 6. "The computer never decides" as a fact, not a promise
- **Control:** the background program has its own database account. It cannot read or change one table. It can call five functions, and none of them changes a claim.
- **In a company:** this is *least privilege*. Ask of every program: what could it do if someone took it over?
- **Test:** `Workers_account_can_do_its_five_jobs_and_nothing_else`.
