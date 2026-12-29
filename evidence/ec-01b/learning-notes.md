# EC-01b learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. Show enough, not everything
- **Threat:** the clinic needs an answer before treatment. If we show too little, it phones the HMO. If we show too much, it learns the patient's history.
- **Control:** the clinic sees what is left, never when or where something was used. "Free again from 10 March 2028" would tell that the last frame was bought on 10 March 2026, so only the patient sees it.
- **In a company:** this is called *data minimization*. Ask of every field: who needs it, and what else does it reveal?
- **Test:** `Answer_holds_only_these_fields_and_no_history` lists every field by name.

## 2. No look without a trace
- **Threat:** somebody at a clinic looks up a neighbour out of curiosity.
- **Control:** first the question is recorded, then the database answers, and only for that record. There is no other door.
- **SQL:** `overview_services` takes the ID of the recorded question, not a member number.
- **Test:** `Database_answers_only_for_a_recorded_question_of_the_same_person_and_clinic`.

## 3. The patient as a witness
- **Idea:** the software cannot know whether the patient is really in the clinic. The patient can. So they see which clinics asked.
- **In a company:** banks tell you about every sign-in for the same reason.
- **Try it:** open the overview as the clinic, then sign in as the patient and read **Who asked about my cover**.

## 4. One rule, three places
- **Threat:** the overview says "covered", the single check says "no", and the reviewer sees something else.
- **Control:** all use the same C# class, `CoverageEvaluator`. The page only shows its answer.
- **Test:** `Overview_single_check_and_claim_decision_agree_for_every_service` compares all of them.

## 5. A gap found by reading, not by an error
- **What happened:** nobody had complained, but while planning we saw that the coverage check ignored the yearly limit. A clinic could read "Covered" with nothing left.
- **Lesson:** before building on something, read how it really works. A missing rule causes no error message.
- **Test:** `Used_up_yearly_limit_is_said_before_care_and_a_waiting_decision_stays_secret`.

## 6. A sentence that is always there says nothing
- **Threat:** if "amounts may change" appeared only while a decision waits, the clinic would learn that one is waiting.
- **Control:** the sentence is always shown.
