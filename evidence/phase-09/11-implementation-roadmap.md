# 11 Implementation roadmap

## Eight stages
The owner decided on 1 January 2027 to work in 8 larger stages, so that each one brings something that can be used. The parts M00 to M17 stay as the work list inside the stages. Nothing was removed.

| Stage | Parts | At the end |
|---|---|---|
| **1. App on your phone** | M00, M01 | The app opens on the phone with logo, colours and welcome pages |
| **2. Sign-in and home for everyone** | M02a, M02b, M03 | Everybody signs in safely, unlocks with a fingerprint, and sees the right menu |
| **3. Patients and front desk** | M04, M05, M06 | A member sees the own cover and appeals; the front desk opens a visit and makes an estimate |
| **4. Authorizations and claims** | M07, M08 | A document is photographed, the insurer is asked, a claim is sent |
| **5. Insurer decides and pays** | M09, M10 | A claim is reviewed, decided and paid by two officers. The whole story works |
| **6. Outside insurers and clinic money** | M11, M12 | Outside answers are written down, and missing money is found |
| **7. Administration** | M13, M14 | Plans, members, staff and the platform are managed |
| **8. Finish and demonstrate** | M15, M16, M17 | Every line of the matrix is verified, and the signed app is ready to show |

**How a stage runs**
- The owner approves four times for each stage: planning, building, acceptance, and the next stage.
- Inside a stage, one part follows the other without a question. After each part, all tests run and the work is saved on the computer.
- Work stops early if a test or proof fails and cannot be repaired safely, if money, an account or a new kind of risk appears, or if a decision belongs to the owner.
- **Stage 1** stops if the two proofs of M00 fail. **Stage 2** builds the sign-in server completely, with its attacks refused, before the app uses it.

## What changed in the proposed order
The owner's first list had 18 steps, and this plan has 18 parts. Four things moved:

| Change | Reason |
|---|---|
| Claims review (proposed M10) comes directly after claims of the clinic | The whole story from request to decision can then be tried early, on two phones or one |
| Settlement and clinic money are two steps | Different people, different rules. Together they are too large |
| Outside insurers come before clinic money | Bills need the answers that are written down there |
| Insurer administration moves from M09 to M13 | It is the hardest to use on a phone and blocks nothing: the demo data has plans and members |

Parity verification joins the last check (M16), because both look at every screen. Security, accessibility and tests are part of **every** part and not only of M16.

## Parts
| Part | Content | Server changes | Shown at the end | Size |
|---|---|---|---|---|
| **M00** Computer and phone | Tools, empty app, cable, certificate | Certificate script only | An empty app on the phone that reads "service available" | Small |
| **M01** Foundation and design | Projects, parts, styles, welcome pages, contract files, GitHub check | One test that writes contract files | Welcome pages on the phone, also at 200% text | Medium |
| **M02a** Sign-in server | OpenIddict, token way, access list tried twice | **Yes, two migrations after a tested backup** | Attacks on the sign-in are refused; website unchanged | Large |
| **M02b** Sign-in in the app | Browser sign-in, lock, sign-out, joining | Small button on the setup page | Real sign-in with two steps and a fingerprint | Large |
| **M03** Frame for all roles | Menu, dashboard, notices, work, account, switching | None | All 11 workspaces open with the right menu | Medium |
| **M04** Member and child | All of My cover, appeals | None | A member appeals on the phone | Medium |
| **M05** Cover and visits | Check, answer, visit | None | The front desk opens a visit | Medium |
| **M06** Benefits and estimates | Overview, estimate, print | None | The patient sees two choices | Medium |
| **M07** Authorizations and files | Both sides, camera, viewer | None | Clinic asks, insurer answers | Large |
| **M08** Claims of the clinic | Draft to appeal | None | A claim is sent | Large |
| **M09** Claims review and computer help | Review, hints, summary | None | The claim is decided on a tablet | Large |
| **M10** Settlement | Two officers, ledger, comparing | None | Two officers pay, one alone is refused | Medium |
| **M11** Outside insurers | Records, proof, second look | None | A colleague checks an answer | Medium |
| **M12** Clinic money | Sums, notes, bills | None | NGN 500 missing is found | Medium |
| **M13** Insurer administration | Plans, clinics, members, settings | None | A plan is made and published | Large |
| **M14** Organization and platform | Staff, questions, activity, platform | None | A new clinic is approved | Medium |
| **M15** Only on a phone | Card, dark theme, links; a code only if approved | Only for the code | Card and dark theme | Small to medium |
| **M16** Full check | Security, accessibility, speed, every line of the matrix | Fixes only | The finished matrix with evidence | Large |
| **M17** Package and demonstration | Signed app, guide, story | None | One story with six people | Small |

```mermaid
flowchart LR
  M00-->M01-->M02a-->M02b-->M03
  M03-->M04
  M03-->M05-->M06-->M07-->M08-->M09-->M10
  M07-->M11-->M12
  M08-->M12
  M03-->M13
  M03-->M14
  M04 & M10 & M12 & M13 & M14-->M15-->M16-->M17
```

## Useful stopping points
| After stage | You have |
|---|---|
| 2 | Proof that the hardest part, signing in, works. **Best moment to rethink** |
| 3 | A complete app for members and parents, and for the front desk |
| 5 | The complete story from cover check to payment |
| 7 | Full parity, before the final check |

## Each stage
Plan, approval, building, tests, report and learning notes, acceptance, push. Each stage updates the matrix, the threat register, START-HERE.md and IMPLEMENTATION.md.

## Going back
Until M02a the server is unchanged. After it, one setting switches the sign-in for apps off, and the website works on. The app lives in its own folder and can be removed without touching the rest.

## Main risks
| Risk | Chance | What we do |
|---|---|---|
| Storage runs out | High | Rule with 40 and 20 GB, measured in M00 |
| The phone's browser refuses the local certificate | Medium | Tried first, in M00 |
| Building in Ubuntu does not work | Medium | Tried first, in M00; Windows as the second choice |
| Packages are not ready for MAUI 11 | Medium | Few packages; small Android parts of our own |
| The work is large: 133 features, about 110 screens | Certain | Saved and tested after each part, useful stopping points, no end date promised |
| App and website grow apart | Medium | Contract files, and the rule that a new website function adds a line to the matrix |
| A yearly MAUI upgrade | Certain | Planned in May 2028 at the latest |
