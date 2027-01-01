# 14 Prompts for Claude Code

One prompt for each step. The owner sends the **planning** prompt first. Building needs a second message after the plan was read.

## Common rules (part of every prompt)
```text
Read CLAUDE.md, IMPLEMENTATION.md sections 2, 3, 10 and 11, PHASE-STATUS.md and evidence/phase-09/.
Check the code before you believe a document. The website, the API rules and all accepted tests stay as they are.
The server decides: no cover, money or rights rule in the app. No WebView. No password in the app. No record stored on the phone.
Made-up data and pretend money only. No paid service, no account, no store, no public address, no push without a separate yes.
Every feature of this step is a line in 02-mobile-feature-parity-matrix.md. Update its status and evidence. Leave nothing out silently.
Run one heavy task at a time; the computer is small. Do not change ports, Docker or other projects.
Plan first: screens, files, tests that must refuse, threats, packages with licence, storage, decisions with a recommendation. Then stop.
After building: section "For every step" in 12-testing-and-acceptance-criteria.md, report, learning notes, READY_FOR_REVIEW, stop.
```

## The four messages
| Step | Message |
|---|---|
| Plan | I authorize planning of Phase 09 M.. only. |
| Build | I approve the M.. plan and authorize building it. |
| Accept | I accept M... You may push it. |
| Continue | I authorize planning of the next step. |

## M00 – Computer and phone
```text
I authorize planning of Phase 09 M00 only: computer and phone.
Show the exact commands, sizes and sources before installing anything. Check free storage first: at least 40 GB,
stop below 20 GB. Install Microsoft's .NET 11 into its own folder, the workload maui-android, Java and the Android
SDK in Ubuntu. Do not touch .NET 10, Docker, other projects or the external drive. Prove with an empty app: build,
install over USB, adb reverse, certificate in app and browser. Report every size.
Read in evidence/phase-09: 03, 04, 13 (ADR-044). Follow the common rules.
```

## M01 – Foundation and design
```text
I authorize planning of Phase 09 M01 only: foundation and design.
Create mobile/ with Core, app and tests, own versions and lock files. Shared parts, colours, font, four states,
form, question, welcome pages. Contract files and their tests on both sides. Extend scans and the GitHub check.
Read in evidence/phase-09: 02 (A, U), 04, 08, 12. Follow the common rules.
```

## M02a – Sign-in server
```text
I authorize planning of Phase 09 M02a only: sign-in server.
OpenIddict in the API with PKCE, tokens without content, tied to the existing session. Two migrations after a
tested backup. Try the whole access list by cookie and by token. Write the attacks first.
Read in evidence/phase-09: 05, 06, 09, 13 (ADR-045). Follow the common rules.
```

## M02b – Sign-in in the app
```text
I authorize planning of Phase 09 M02b only: sign-in in the app.
Browser sign-in, renewal, sign-out everywhere, app lock with the Keystore, covered screen, joining, request for
access, too-old version. No password field in the app.
Read in evidence/phase-09: 02 (A03, A04, B), 05, 06. Follow the common rules.
```

## M03 – Frame for all roles
```text
I authorize planning of Phase 09 M03 only: frame for all roles.
Menus of all 11 workspaces, dashboard, notices, all work, account, switching organizations without leftovers.
Read in evidence/phase-09: 02 (B07 to B09, C), 07. Follow the common rules.
```

## M04 – Member and child
```text
I authorize planning of Phase 09 M04 only: member and child.
All of My cover, appeals, children. Member words, hidden steps, the 18th birthday.
Read in evidence/phase-09: 02 (T). Follow the common rules.
```

## M05 – Cover and visits
```text
I authorize planning of Phase 09 M05 only: cover and visits.
Check, answer, visit, services, check again, close.
Read in evidence/phase-09: 02 (D, E). Follow the common rules.
```

## M06 – Benefits and estimates
```text
I authorize planning of Phase 09 M06 only: benefits and estimates.
All benefits of a patient, estimates with a second choice, choosing, printing.
Read in evidence/phase-09: 02 (D02, E08 to E10). Follow the common rules.
```

## M07 – Authorizations and files
```text
I authorize planning of Phase 09 M07 only: authorizations and files.
Both sides of a request, clock, treated, decisions, second approval, taking back. Camera, sending, scanning,
viewer.
Read in evidence/phase-09: 02 (E05, F), 05, 06. Follow the common rules.
```

## M08 – Claims of the clinic
```text
I authorize planning of Phase 09 M08 only: claims of the clinic.
Draft, services, documents, linked authorizations, complete?, sending, accepting, appealing.
Read in evidence/phase-09: 02 (E06, G). Follow the common rules.
```

## M09 – Claims review and computer help
```text
I authorize planning of Phase 09 M09 only: claims review and computer help.
Taking, asking, deciding, second approval, hints, document beside claim, summary with sources. The model stays off;
no paid call.
Read in evidence/phase-09: 02 (H). Follow the common rules.
```

## M10 – Settlement
```text
I authorize planning of Phase 09 M10 only: settlement.
Preparing, authorizing by a second officer, lost answers, reversal, ledger, comparing. Pretend money only.
Read in evidence/phase-09: 02 (I). Follow the common rules.
```

## M11 – Outside insurers
```text
I authorize planning of Phase 09 M11 only: outside insurers.
Records, proof, second look, doubt, end, own list. Never the word approved.
Read in evidence/phase-09: 02 (J). Follow the common rules.
```

## M12 – Clinic money
```text
I authorize planning of Phase 09 M12 only: clinic money.
Claim with amounts, sums inside and outside never added, differences, notes, bills, taking back.
Read in evidence/phase-09: 02 (L). Follow the common rules.
```

## M13 – Insurer administration
```text
I authorize planning of Phase 09 M13 only: insurer administration.
Plans, versions, all settings of benefits and services, publishing with the list of restarts, clinics, members,
accounts, guardians, settings.
Read in evidence/phase-09: 02 (P). Follow the common rules.
```

## M14 – Organization and platform
```text
I authorize planning of Phase 09 M14 only: organization and platform.
Staff, duties, questions, activity, requests for access, organizations, health.
Read in evidence/phase-09: 02 (Q, R, S). Follow the common rules.
```

## M15 – Only on a phone
```text
I authorize planning of Phase 09 M15 only: only on a phone.
Simple card, dark theme, links that only open. The card with a code only if the owner has approved it separately.
Read in evidence/phase-09: 10. Follow the common rules.
```

## M16 – Full check
```text
I authorize planning of Phase 09 M16 only: full check.
OWASP MASVS chapter by chapter, accessibility, speed, every line of the matrix by hand. Run the matrix script again
over the newest code. Report gaps honestly.
Read in evidence/phase-09: 02, 06, 08, 12. Follow the common rules.
```

## M17 – Package and demonstration
```text
I authorize planning of Phase 09 M17 only: package and demonstration.
Signed release version, key in the private folder with a backup, guide, one story with six people. No store, no
account, no publishing.
Read in evidence/phase-09: 11, 16. Follow the common rules.
```
