# 14 Prompts for Claude Code

One prompt for each stage. The owner sends the **planning** prompt first. Building needs a second message after the plan was read.

## Common rules (part of every prompt)
```text
Read CLAUDE.md, IMPLEMENTATION.md sections 2, 3, 10 and 11, PHASE-STATUS.md and evidence/phase-09/.
Check the code before you believe a document. The website, the API rules and all accepted tests stay as they are.
The server decides: no cover, money or rights rule in the app. No WebView. No password in the app. No record stored on the phone.
Made-up data and pretend money only. No paid service, no account, no store, no public address, no push without a separate yes.
Every feature of this stage is a line in 02-mobile-feature-parity-matrix.md. Update its status and evidence. Leave nothing out silently.
Run one heavy task at a time; the computer is small. Do not change ports, Docker or other projects.
Plan first: screens, files, tests that must refuse, threats, packages with licence, storage, decisions with a recommendation. Then stop.
Work through the parts in order without asking in between. After each part: all tests, save locally. Stop early only if a proof or
test fails and cannot be repaired safely, or for money, accounts, a new kind of risk or a decision of the owner.
After building: section "For every step" in 12-testing-and-acceptance-criteria.md, report, learning notes, READY_FOR_REVIEW, stop.
```

## The four messages
| For | Message |
|---|---|
| Planning | I authorize planning of Phase 09 stage N only. |
| Building | I approve the plan of stage N and authorize building it. |
| Accepting | I accept stage N. You may push it. |
| Continuing | I authorize planning of the next stage. |

## Stage 1 – App on your phone
```text
I authorize planning of Phase 09 stage 1 only: App on your phone.
At the end: The app opens on the phone with logo, colours and welcome pages.

M00 Computer and phone. Show the exact commands, sizes and sources before installing anything. Check free storage
first: at least 40 GB, stop below 20 GB. Install Microsoft's .NET 11 into its own folder, the workload 
maui-android, Java and the Android SDK in Ubuntu. Do not touch .NET 10, Docker, other projects or the external drive.
Prove with an empty app: build, install over USB, adb reverse, certificate in app and browser. Report every size.
Read: 03, 04, 13 (ADR-044).
M01 Foundation and design. Create mobile/ with Core, app and tests, own versions and lock files. Shared parts,
colours, font, four states, form, question, welcome pages. Contract files and their tests on both sides. Extend
scans and the GitHub check. Read: 02 (A, U), 04, 08, 12.
Follow the common rules.
```

## Stage 2 – Sign-in and home for everyone
```text
I authorize planning of Phase 09 stage 2 only: Sign-in and home for everyone.
At the end: Everybody signs in safely, unlocks with a fingerprint, and sees the right menu.

M02a Sign-in server. OpenIddict in the API with PKCE, tokens without content, tied to the existing session. Two
migrations after a tested backup. Try the whole access list by cookie and by token. Write the attacks first. Read:
05, 06, 09, 13 (ADR-045).
M02b Sign-in in the app. Browser sign-in, renewal, sign-out everywhere, app lock with the Keystore, covered screen,
joining, request for access, too-old version. No password field in the app. Read: 02 (A03, A04, B), 05, 06.
M03 Frame for all roles. Menus of all 11 workspaces, dashboard, notices, all work, account, switching organizations
without leftovers. Read: 02 (B07 to B09, C), 07.
Follow the common rules.
```

## Stage 3 – Patients and front desk
```text
I authorize planning of Phase 09 stage 3 only: Patients and front desk.
At the end: A member sees the own cover and appeals; the front desk opens a visit and makes an estimate.

M04 Member and child. All of My cover, appeals, children. Member words, hidden steps, the 18th birthday. Read: 02
(T).
M05 Cover and visits. Check, answer, visit, services, check again, close. Read: 02 (D, E).
M06 Benefits and estimates. All benefits of a patient, estimates with a second choice, choosing, printing. Read: 02
(D02, E08 to E10).
Follow the common rules.
```

## Stage 4 – Authorizations and claims
```text
I authorize planning of Phase 09 stage 4 only: Authorizations and claims.
At the end: A document is photographed, the insurer is asked, a claim is sent.

M07 Authorizations and files. Both sides of a request, clock, treated, decisions, second approval, taking back.
Camera, sending, scanning, viewer. Read: 02 (E05, F), 05, 06.
M08 Claims of the clinic. Draft, services, documents, linked authorizations, complete?, sending, accepting,
appealing. Read: 02 (E06, G).
Follow the common rules.
```

## Stage 5 – Insurer decides and pays
```text
I authorize planning of Phase 09 stage 5 only: Insurer decides and pays.
At the end: A claim is reviewed, decided and paid by two officers. The whole story works.

M09 Claims review and computer help. Taking, asking, deciding, second approval, hints, document beside claim,
summary with sources. The model stays off; no paid call. Read: 02 (H).
M10 Settlement. Preparing, authorizing by a second officer, lost answers, reversal, ledger, comparing. Pretend
money only. Read: 02 (I).
Follow the common rules.
```

## Stage 6 – Outside insurers and clinic money
```text
I authorize planning of Phase 09 stage 6 only: Outside insurers and clinic money.
At the end: Outside answers are written down, and missing money is found.

M11 Outside insurers. Records, proof, second look, doubt, end, own list. Never the word approved. Read: 02 (J).
M12 Clinic money. Claim with amounts, sums inside and outside never added, differences, notes, bills, taking back.
Read: 02 (L).
Follow the common rules.
```

## Stage 7 – Administration
```text
I authorize planning of Phase 09 stage 7 only: Administration.
At the end: Plans, members, staff and the platform are managed.

M13 Insurer administration. Plans, versions, all settings of benefits and services, publishing with the list of
restarts, clinics, members, accounts, guardians, settings. Read: 02 (P).
M14 Organization and platform. Staff, duties, questions, activity, requests for access, organizations, health.
Read: 02 (Q, R, S).
Follow the common rules.
```

## Stage 8 – Finish and demonstrate
```text
I authorize planning of Phase 09 stage 8 only: Finish and demonstrate.
At the end: Every line of the matrix is verified, and the signed app is ready to show.

M15 Only on a phone. Simple card, dark theme, links that only open. The card with a code only if the owner has
approved it separately. Read: 10.
M16 Full check. OWASP MASVS chapter by chapter, accessibility, speed, every line of the matrix by hand. Run the
matrix script again over the newest code. Report gaps honestly. Read: 02, 06, 08, 12.
M17 Package and demonstration. Signed release version, key in the private folder with a backup, guide, one story
with six people. No store, no account, no publishing. Read: 11, 16.
Follow the common rules.
```
