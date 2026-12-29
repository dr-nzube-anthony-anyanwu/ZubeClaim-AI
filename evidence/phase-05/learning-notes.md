# Phase 05 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try. All money is pretend.

## 1. Two people for one large decision
- **Threat:** one reviewer approves a very large claim for a friend.
- **Control:** above NGN 250,000 a second reviewer must agree. Until then the clinic sees nothing.
- **C#:** `decimal` holds money exactly. The rule is one comparison, `insurerPays > limit`, so exactly NGN 250,000 still needs one person.
- **Test:** `Large_decision_waits_for_another_reviewer_and_stays_hidden_from_the_clinic`.

## 2. The missing answer
- **Threat:** we send a payment, the line drops, and someone presses the button again. The clinic is paid twice.
- **Control:** first we save "sending", then we call the service, then we save the answer. If the answer is lost, we ask what happened. We never guess.
- **The key:** every attempt carries the same ID, so the service recognizes a repeat.
- **In a company:** bank transfers and card payments work this way. It is one of the most useful ideas in this project.
- **Test:** `Lost_answer_is_looked_up_and_never_paid_again`.
- **Try it:** use a claim where the insurer pays an amount ending in .77.

## 3. Double-entry bookkeeping
- **Idea:** money never appears or disappears; it moves. Every payment is written twice, once with a plus and once with a minus. The total must be zero.
- **Example:** claims cost +13,500.00, simulated bank -13,500.00.
- **Threat:** someone writes only one side, or changes an old line.
- **Control:** lines can only be added, and the database checks the total before it saves.
- **SQL:** a `DEFERRABLE` trigger waits until the end of the transaction, because after the first line the total is briefly not zero.
- **Test:** `Database_refuses_dishonest_bookkeeping`.

## 4. Mistakes are reversed, never erased
- **Threat:** someone hides a wrong payment by deleting it.
- **Control:** a reversal is a new, opposite payment with a reason and two officers. Both stay visible.
- **Test:** `Reversal_needs_two_people_and_keeps_the_original`.

## 5. Reconciliation
- **Idea:** compare two independent lists of the same payments: ours and the service's.
- **C#:** the comparison is a plain function, `Reconciliation.Compare`, with no database, so every kind of difference is easy to test.
- **In a company:** finance teams do this every day. It finds what every other check missed.
- **Test:** `Every_kind_of_difference_is_found`.

## 6. A gap found by writing it down
While describing the appeal rule, we compared the sentence with the code. They differed: after an appeal, a reviewer who had refused the claim could still block the new decision. A new migration closed the gap, and a test now covers it.
- **Test:** `Appeal_of_a_large_decision_needs_two_new_reviewers`.
- **Lesson:** describing a rule in plain words is also a way of testing it.
