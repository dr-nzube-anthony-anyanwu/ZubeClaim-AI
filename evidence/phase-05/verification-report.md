# Phase 05: verification report

Date: 29 December 2026. Code tested: commit `0f494b4`. Result: **ACCEPTED by the owner, 29 December 2026**. Phase 06 is not authorized. All money is pretend.

## Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| FR-09 Simulated payment and reconciliation; reviewer cannot pay; no double payment | PASS | `SettlementTests`, `SettlementSeparationTests`, `ReconciliationTests` |
| Two reviewers above an adjustable amount, starting at NGN 250,000 | PASS | `SecondApprovalTests` |
| Two different officers for each payment and each reversal | PASS | `SettlementTests` |
| Partly approved claims payable after acceptance or 14 days | PASS | `SettlementTests` |
| Ledger always balances and cannot be edited | PASS | `SettlementSeparationTests` |
| A refused payment or a lost answer never causes a second payment | PASS | `SettlementTests` |

## Tests
| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| Backend, with the real database | 209 | 0 | 0 |
| Frontend code | 20 | 0 | 0 |
| Production website over HTTPS | 18 | 0 | 0 |
| **Total** | **247** | **0** | **0** |

Two clean builds from fresh copies: 0 warnings, 0 errors, no files changed.

**Do the tests catch mistakes?** Eight protections were broken on purpose in throwaway copies.
- Seven were caught by a failing test: treating a lost answer as a refusal, letting the preparer authorize, showing the clinic an unconfirmed decision, believing "not found" too early, not giving the yearly limit back after a reversal, letting earlier reviewers confirm an appeal, and answering an overload with an unexpected error.
- One did not fail a test: with our program's locks removed, the database alone still prevented a double payment. The second layer works, but no test proves the program's locks by themselves.

## Found and fixed during the phase
1. **Appeals of large claims:** a reviewer who had refused a claim could still block the new decision by sending it back. Now nobody who stood behind an earlier decision can confirm or return the new one.
2. **Busy computer:** one test failed now and then. The cause was in the server: people waiting more than 3 seconds for the same claim got an unexpected error (500). They now wait up to 10 seconds, then see "The system is busy" (503). No data was affected. This came from Phase 04.

## Security scans
All nine passed: Gitleaks (files and history), .NET packages (0 advisories), npm, Semgrep, Trivy (project and both images) and the software bill of materials. The image scans report only problems that have a fix. The ClamAV findings without a fix, accepted in Phase 04, were not counted again.

## Real browser
Six fictional people in Microsoft Edge, each with a separate sign-in, were driven through the pages by a script: changing the second-approval amount, a large decision with two reviewers, payment by two officers, acceptance by the clinic, a lost answer, reconciliation, a reversal, and refusals for the wrong roles. All 15 steps passed, with no unexpected browser errors and no personal data in the API log. The limit on sign-in attempts was raised for this run, because six people joined within a minute. This run is not part of the automatic tests.

## Migrations
A Phase 04 scratch copy was upgraded to the first two Phase 05 migrations, and its structure was compared with the local database. The third migration, which replaces one rule, was applied to both local databases but not rehearsed on a scratch copy.

## For your review
1. **The administrator can change the second-approval amount alone.** The change is recorded, but not the old and new amounts (TR-35).
2. **An appeal of a large claim can need four reviewers.** The demo insurer has two, so invite more to try that case.

## Known limits
- Two dishonest people working together are recorded, not stopped.
- Claims just below the limit are not flagged until Phase 07.
- A reversed claim is finished; it cannot be paid again.
- Members cannot appeal by themselves until Phase 06.
- Still open: sign-in reset for an only administrator (TR-21) and leaked-password checks (TR-02).
- CI on GitHub for this phase: **NOT RUN** until pushed.

## Owner acceptance
Dr. Anthony Anyanwu accepted Phase 05 on 29 December 2026, including the two items under "For your review". The known limits above stay open.
