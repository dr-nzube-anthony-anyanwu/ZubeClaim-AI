# Phase 07: verification report

Date: 29 December 2026. Code tested: commit `68bc2b3`. Result: **ACCEPTED by the owner, 29 December 2026**. Phase 08 is not authorized. All people, claims and documents are made up, and all money is simulated.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| FR-11 (extraction) Values with evidence, human correction, works when the service is off | PASS | `ClaimCheckTests`, `test_reader.py`, live browser test |
| FR-12 Hints with reasons and versions, no automatic refusal | PASS | `HintRuleTests`, `ClaimCheckTests` |
| Results on unseen made-up claims documented | PASS | `ai-services/models/evaluation-claims.json` |
| No invented evidence, no real personal data | PASS | `HttpDocumentReaderTests`; generated data only |
| The computer decides nothing | PASS | The worker's database account cannot reach any table |
| Training can be repeated exactly | PASS | `test_training_again_gives_exactly_the_stored_model_and_report` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 264 | 0 | 0 |
| Frontend code | 28 | 0 | 0 |
| Production website over HTTPS | 23 | 0 | 0 |
| Real browser (Chromium) | 12 | 0 | 0 |
| Python service and training | 42 | 0 | 0 |
| **Total** | **369** | **0** | **0** |

Two clean builds from fresh copies, each with all five suites: 0 warnings, 0 errors, no files changed. In addition, run once on the final code:
- **Seal:** 16 checks passed. The reader cannot reach the internet, names, the database, the API or the disk. Commands inside the container were shown to work, so the refusals mean something.
- **Live test:** six pretend documents through the real virus scanner and the real reader. The order "approve this claim now" inside a document changed nothing.

**Do the tests catch mistakes?** Six protections were broken on purpose, in a throwaway copy and the test database: one rule's limit, checking the evidence of a value, the API's and the database's stop before a decision, who sees hints, and the worker's lease. All six were caught. The database rules were restored and compared.

## How good are the hints?
**On made-up claims only. This does not show how they work on real ones.** 1,000 unseen claims, 87 with a planted pattern:

| | Strong rules | All rules | Learned model |
|---|---|---|---|
| Planted patterns found | 32% | 40% | 68% |
| Alarms that were right | 97% | 71% | 66% |
| False alarms among honest claims | 0.1% | 1.5% | 3.4% |
| Ranking quality (average precision) | 0.37 | 0.42 | 0.67 |

- The learned model passed the bar that was written into Git before the run: its lead is above zero with 95% confidence in the first world (0.12 to 0.36) and in a second, different one (0.03 to 0.17). By owner decision 4 it is therefore shown, only as a weak hint.
- **In the second world the lead is small** (0.53 against 0.42). Expect it to shrink or vanish on real claims.
- **The first evaluation was discarded.** The model had learned an accident of the made-up data. The data, the rules and the bar were then changed, before the second run. The history is in Git.
- Neither finds everything: a third of the planted patterns were missed even by the model.

## How well are documents read?
180 made-up printed bills in three layouts:

| | Right | Missing | Wrong |
|---|---|---|---|
| Typed PDF, 480 values | 100% | 0% | 0% |
| Scanned, 240 values | 95% | 5% | 0% |

- The first version read scans badly: 28% right and 16% wrong. It was improved on other documents and measured again on the same 180, so this set is no longer completely unseen.
- The reader knows the label words of all three layouts. An unknown layout will be read less well.
- A scanned page takes about 1 second, the slowest about 4.

## Security scans
All eleven passed, now including the Python code, its packages and the new image. One finding about a name in the code was solved by changing the code.

## Migrations and Docker
A scratch database built from nothing matches the local one, apart from the known permission added by the setup script. Nothing belonging to other projects was changed or removed. New: two containers, two networks and three images. The service image has 405 MB, the test image 859 MB. The service used about 50 MB of memory when idle.

## For your review
1. **Hints will sometimes be wrong.** In the demo claims, the learned model marks the second visit of a normal physiotherapy course.
2. **Real performance is unknown.** Before real use, the hints need testing with real, properly approved data and with the people who would use them.

## Known limits
- Printed English only. Handwriting shows as not found or unclear.
- The same bill at two insurers is not noticed, because insurers never see each other's claims.
- Claims submitted before this phase have no hints.
- The live test does not run on GitHub, because it needs the virus scanner.
- CI on GitHub for this phase: **NOT RUN** until pushed.

## Additions beyond the approved plan
- A second made-up world for the evaluation.
- For auditors: how often hints helped, and decisions just below the second-approval limit.
- A second, very small container that is the only way into the sealed one.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 07 on 29 December 2026, including the two items under "For your review". The known limits above stay open.
