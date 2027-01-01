# 10 Things only a phone can do

**Essential** belongs to the plan. **Optional** needs the owner's yes at M15. **Not now** is recommended against.

| Feature | Judgement | How | Step |
|---|---|---|---|
| Unlocking with fingerprint or face | **Essential** | Opens the key of the session. Never a new way to sign in | M02 |
| Covered screen, automatic lock | **Essential** | See [05](05-authentication-and-security.md) | M02 |
| Camera for documents | **Essential** | Take, crop, check the picture, send. One page is one file, as the API allows. Several pages as one PDF: optional | M07 |
| Weak connection | **Essential** | Small lists, clear state, nothing sent twice, typed text stays while the app is open | Every step |
| Tablets and holding sideways | **Essential** | List and detail side by side | Every step |
| TalkBack and large text | **Essential** | See [08](08-mobile-design-system.md) | Every step |
| Opening and saving documents | **Essential** | Opens inside the app; saving a copy after a warning | M07 |
| Printing an estimate | **Essential,** because the website has it | Android's print function | M06 |
| Membership card, simple | Recommended | Name, plan, member number, dates, "fictional". Shows nothing new | M15 |
| Dark theme | Recommended | The website has none | M15 |
| Links that open a screen | Recommended, small | Only between our own pages and the app, only to look, never to act | M15 |
| Membership card with a code to scan | Optional, own decision | See below | M15 |
| Notices on a locked phone | **Not now** | See below | Later |
| Working without a connection | **Not now** | Records would have to be stored on the phone, and cover or money could be outdated. An old "covered" is worse than no answer | No |

## The card with a code
**Use:** the member shows a code, the clinic scans it, and nobody types a member number or a birth date.

**Problem:** today a clinic must know both the member number and the birth date. That is a promise about privacy (ADR-019). A fixed code could be photographed and used again.

**A safe way:** the member's app asks the server for a random code. It is good for two minutes and once. It says nothing by itself. The clinic's app sends it, and the server answers like a normal check and records who asked. This needs one new table, two addresses and a change of a promise, so it is a separate decision. Without it, the card is only a picture of what My cover shows.

## Notices on a locked phone
**Use:** "An insurer has answered".

**Problem:** Android delivers them through Google's service on the internet. It is free, but needs a Google account for the project, and our system, which today reaches nobody, would have to call out. Google would learn when which phone gets news.

**Base plan instead:** a bell inside the app, refreshed while it is open. The text and the place for later notices are prepared behind an interface, with a pretend sender for tests. If the system is ever published, the notice itself should only say "There is news in ZubeClaim".

## Scanning
Scanning is needed only for the card with a code. Of the two known free packages, the licences and the support for MAUI 11 were not confirmed in planning. No package is chosen before the decision.
