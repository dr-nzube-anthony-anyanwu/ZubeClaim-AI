# Phase 08: verification report

Date: 29 December 2026. Code tested: commits `8bc2f69` and `400c267`, which differ only in one build setting and its documentation. Result: **ACCEPTED by the owner, 29 December 2026**. Phase 09 is not authorized. All people and claims are made up, and all payments are simulated. The cost of the language model was real: about 1.3 US cents.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| No assistant can approve or pay | PASS | `SummaryTests`, `OpenRouterGatewayTests`: no tools, no rights on tables |
| Invented evidence is rejected | PASS | `SummaryCheckTests`, `SummaryTests` |
| People can work when the model is off, slow, wrong or out of budget | PASS | `SummaryTests`, browser tests |
| Orders hidden in text do nothing | PASS | `SummaryTests` writes orders into every field a clinic can reach |
| Questions stay inside one organization and a fixed list | PASS | `QuestionTests`, `SafeQuestionTests` |
| Limits on calls, time and money | PASS | `SummaryTests`, enforced by the database |
| Costs and quality reported honestly | PASS | Below, with every text in `live-measurement.json` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 360 | 0 | 0 |
| Frontend code | 30 | 0 | 0 |
| Production website over HTTPS | 24 | 0 | 0 |
| Real browser (Chromium) | 14 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **470** | **0** | **0** |

Two clean builds from fresh copies, each with all five suites: 0 warnings, 0 errors, no files changed. No automatic test reaches a real language model. The 16 checks of the sealed reader passed as well.

**Do the tests catch mistakes?** Six protections were broken on purpose, in a throwaway copy and the test database: the money limit, the number check, the "keep no data" demand, the neutral name for unknown codes, saving a paid text before a crash, and the word filter for questions. All six were caught.

## Live measurement
Approved by the owner in two steps: 25 and then 10 made-up claims. Every text was read next to its facts by Claude, not by an independent person.

| | First, 25 claims | Second, 10 other claims | Built-in summary |
|---|---|---|---|
| Written by the model | 25 | 7 | |
| Accepted at the first try | 23 | 7 | |
| Invented facts found when reading | 0 | 0 | none possible |
| Words on average | 91 | 56 | 57 to 61 |
| Middle time | 2.1 s | 1.9 s | under 0.1 s |
| Cost per summary | $0.0004 | $0.0005 | free |

- **After the first run** the instructions were changed: shorter, problems first. The built-in summary was improved in the same way.
- **In the second run** three claims fell back to the built-in summary. Our check had wrongly rejected two correct texts, four answers were cut off by our own length limit, and the last claim met the limit of 40 calls. Check and length limit were corrected, and the two texts are now tests. **The corrected version has not been measured live.**
- **Cost:** $0.0133 reported by OpenRouter; $0.0182 counted by our limits, because four failed calls count at their highest price.
- **Judgement:** the model's texts read a little more smoothly but tell the reviewer nothing that the built-in summary does not. Recommendation: leave it off for daily use, switch it on for demonstrations.
- 35 claims are few. This is not proof of quality.

## Found and fixed during the phase
1. A crash right after a paid answer would have lost it and paid again.
2. Our own question reader answered "How many claims got turned away?" with the number of all claims. It now asks back when unsure.
3. Our facts said "the insurer would pay NGN 0.00" without mentioning that an unlisted service was not counted.
4. The project did not build in a terminal where another .NET version came first.

## Security scans, migrations and Docker
All eleven scans passed. A scratch database built from nothing matches the local one, apart from the known permission. Nothing belonging to other projects was changed or removed.

## For your review
1. **Once switched on, plan codes, amounts and rule results leave this computer.** Only companies that promise to keep nothing are allowed, but we cannot verify that promise.
2. **The check proves sources and numbers, not good judgement.** A true sentence can still stress the wrong thing.

## Known limits
- Choosing a statistic with a language model has only been tested with a stand-in: live **NOT RUN**.
- One prompt, one language and a few models were tried. Models and prices change.
- The plan asked for 60 measured claims; 35 were measured live, because of the small budget.
- There is no separate settlement assistant; payment questions are covered by the safe questions and the comparison of Phase 05.
- CI on GitHub for this phase: **NOT RUN** until pushed.

## Changes to the approved plan
- Cheap paid models with routing by difficulty instead of free ones, by owner decision.
- One Microsoft framework package with 18 more behind it, some already part of .NET, after a successful trial.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 08 on 29 December 2026, including the two items under "For your review". The known limits above stay open.
