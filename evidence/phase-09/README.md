# Phase 09: the full mobile app, plan

**Status:** plan **ACCEPTED by the owner on 1 January 2027**, with the decisions N1 to N12 as recommended. Nothing is installed or built. Planning of stage 1 is authorized; building is not.

**The change of scope (owner, 1 January 2027):** the app is a full counterpart of the website for all roles, and no longer only for members. Android comes first, with .NET MAUI and C#.

| File | Content |
|---|---|
| [01](01-mobile-product-requirements.md) | What the app must do, and what not |
| [02](02-mobile-feature-parity-matrix.md) | Every function of the website and its place in the app |
| [03](03-environment-readiness.md) | What is needed on the computer |
| [04](04-mobile-architecture.md) | How the app is built |
| [05](05-authentication-and-security.md) | Sign-in and protection |
| [06](06-mobile-threat-model.md) | Threats, controls and tests |
| [07](07-screen-inventory-and-navigation.md) | Screens and menus for each role |
| [08](08-mobile-design-system.md) | Look, words and accessibility |
| [09](09-api-compatibility-and-gaps.md) | What the API can do already, and what is missing |
| [10](10-mobile-exclusive-features.md) | Things only a phone can do |
| [11](11-implementation-roadmap.md) | The eight stages and their parts M00 to M17 |
| [12](12-testing-and-acceptance-criteria.md) | Tests and when a step is done |
| [13](13-architecture-decision-drafts.md) | Draft decisions ADR-044 to ADR-052 |
| [14](14-claude-code-prompts.md) | One prompt for each stage |
| [15](15-desktop-and-cross-platform-readiness.md) | iPhone, Windows and Mac later |
| [16](16-cost-and-dependency-assessment.md) | Costs, packages and licences |
| [17](17-proposed-project-updates.md) | Proposed changes to CLAUDE.md and the other project files |

## Decisions for the owner
| No. | Question | Recommendation |
|---|---|---|
| N1 | Which version? | MAUI 11 for the app; the API stays on .NET 10. MAUI 10 ends on 11 May 2027 |
| N2 | Where to build and test? | In Ubuntu, with a real Android phone on a USB cable. No emulator on this computer |
| N3 | How to sign in? | The free OpenIddict inside our API, with Authorization Code and PKCE. Two database migrations in M02a |
| N4 | Where to type passwords? | In the phone's own browser, never in the app. This concerns five pages (B01 to B05), and they count as parity |
| N5 | How long does a session last? | As on the website: 30 minutes without use, 8 hours in total. A fingerprint only unlocks |
| N6 | Store records for work without a connection? | No |
| N7 | Notices on a locked phone? | Not now, because they need Google's service. A bell inside the app instead |
| N8 | Documents on the phone? | They open inside the app. Saving a copy only after a warning |
| N9 | Membership card? | A simple card in M15. A card with a code to scan is a separate decision, because it changes a promise about privacy |
| N10 | Order of the work? | Eight stages with the parts M00 to M17, as in [11](11-implementation-roadmap.md). Changed from single steps to stages by the owner on 1 January 2027 |
| N11 | Oldest Android version? | Android 10. It depends on the owner's phone: the model named by the owner can meet it; its installed version is still to be read |
| N12 | Storage? | At least 40 GB free before M00. The owner decides what to remove |
