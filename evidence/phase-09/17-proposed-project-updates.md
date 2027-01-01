# 17 Proposed updates to the project files

The owner approved this on 1 January 2027. What belongs to the plan is written into the files; what names a later step follows with that step.

## CLAUDE.md
In "Implementation contract", replace "MAUI Android after web" with:
> .NET MAUI Android app in `mobile/` (Phase 09), a full counterpart of the website for all roles

Add at the end:
> ## Mobile app (Phase 09)
> - The plan is in evidence/phase-09. It has 8 stages with the parts M00 to M17. Each stage needs four approvals.
> - The server decides. The app holds no rule about cover, money or rights, stores no record, and never asks for a password.
> - No WebView, no homemade tokens, no Google or Apple service, no store and no network exposure without the owner's approval.
> - Every function of the website has a line in the parity matrix. Whoever adds a function to the website adds a line.
> - The phone is connected by USB only. Ports stay as in ADR-014.

## IMPLEMENTATION.md
| Section | Change |
|---|---|
| 2 | Phase 09: plan accepted, step and state |
| 5 | The folder `mobile/` and where to find what, from M01 on |
| 7 | New recipe "Add a function to website and app" |
| 8 | Commands for building, installing and testing the app, from M00 on |
| 11 | Open: notices, card with a code, limits for each device, yearly MAUI upgrade |
| 12 | Replaced by a link to this folder: the questions there are answered |

## PHASE-STATUS.md
A new table "Phase 09, mobile app" with the plan and the eight stages, each NOT_STARTED, and these entries:
> - 1 January 2027: the owner authorized Phase 09 planning only and changed its scope: a full counterpart of the website for all roles, with .NET MAUI, Android first.
> - (date): plan accepted, with the decisions N1 to N12.

## CLAUDE-CODE-PROMPTS.md
The old prompt for Phase 09 is replaced by: "See `evidence/phase-09/14-claude-code-prompts.md`. One prompt for each stage."

## Other documents
| File | Change |
|---|---|
| docs/02 | FR-16 becomes "Android app with every function of the website for all roles", with MR-01 to MR-10 |
| docs/20 | Phase 09 gets eight stages with the parts M00 to M17. Exit: parity matrix complete |
| docs/06 | MAUI 11, OpenIddict, from the step in which they arrive |
| docs/05, 08, 09 | Sign-in for apps, with M02 |
| docs/10, 21 | Mobile threats, with each step |
| docs/17 | Mobile design, with M01 |
| docs/22 | Setup of the Android tools, with M00 |
| README.md, START-HERE.md | A mobile part, as soon as something can be tried |
| ARCHITECTURE-DECISIONS.md | ADR-007 completed; ADR-044 to ADR-052 with their steps |
