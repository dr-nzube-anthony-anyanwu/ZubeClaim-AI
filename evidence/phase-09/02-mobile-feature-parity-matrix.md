# Mobile feature parity matrix

This is the document that the owner asked for as MOBILE-FEATURE-PARITY-MATRIX.md. It lists everything the website can do today (commit `c80dc5a`) and where it goes in the app.

**How complete is it?** It was compared with the code by a script on 1 January 2027. All 37 pages of the website, all 184 addresses of the API and all 106 named buttons and folding sections found in the code appear in the 135 features below. A script cannot judge meaning, so M16 checks every line again by hand on a phone.

**Left out on purpose: nothing that a person can do on the website.** Two lines have no mobile screen because the website has none either: B10, a technical check, and Q06, an API function without a page.
**Needs the owner's yes:** five password pages (B01 to B05) open in the phone's own browser and not inside the app. The reason is in [05](05-authentication-and-security.md).

## How to read it
**Roles:** FD front desk, ID insurance desk, BI billing, CA clinic administrator (sees what the own duties allow), IA insurer administrator, CR claims reviewer, SO settlement officer, AU auditor, ME insured member, GU verified parent or guardian, PO platform operator, PU without signing in.

**Stages 1 to 8 and their parts M00 to M17** are in [11](11-implementation-roadmap.md). **Addresses** start with `/api/v1`, except the two health checks.

**Existing security controls.** They stay as they are, and every line must still pass them from the app:

| Code | Control |
|---|---|
| K1 | Rights are read from the database at every request |
| K2 | Role or duty rule on the address |
| K3 | The database filters rows again (row-level security) or answers through a prepared function |
| K4 | Two-step sign-in needed (for clinic billing, insurer staff, members and the operator) |
| K5 | Anti-forgery token on every change |
| K6 | Version check: an outdated screen gets 409 |
| K7 | Key that makes a repeated press count once |
| K8 | Limit on the number of tries |
| K9 | Written into the activity record |
| K10 | A second person, or a different one, must act |
| K11 | File recognized by content, scanned, encrypted, locked until clean |
| K12 | Question before a final step |
| K13 | The clinic and the member cannot notice a second reviewer |
| K14 | Only the data this person needs is sent |

**Backend change** means a change for this feature alone. Changes that every line needs, such as the sign-in server, are in [09](09-api-compatibility-and-gaps.md).

**Status** is the same everywhere today: *planned*. **Evidence** is empty until a step is verified; then the name of the test and the report go there.


## A. Before sign-in

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| A01 | Product story: home page with product tour, and the pages for clinics, insurers and members | `/`, `/solutions/[who]` | PU | None | K14 | Welcome screens with the same story and pictures, drawn natively | None | 1, M01 | The same statements as the website; nothing is promised that is not built | Planned | — |
| A02 | Privacy, terms, security and accessibility texts | `/privacy`, `/terms`, `/security`, `/accessibility` | PU | None | None needed | Native text pages, also reachable from Account | None | 1, M01 | Texts match the website word for word; readable at 200% text size | Planned | — |
| A03 | How to join: "I have an invitation", and what clinics, insurers and members must do | `/create-account` | PU | None | None needed | Native page with three choices | None | 2, M02 | All three ways are explained; no registration without an invitation | Planned | — |
| A04 | Ask for access: "Request access", "Send request" | `/create-account/request` | PU | `POST /access-requests`<br>`GET /auth/csrf` | K5 K8 K14 | Native form | None | 2, M02 | One answer for everybody; 429, 503 and switched-off answers are shown clearly | Planned | — |
| A05 | Shows whether the service is available | `/sign-in` | PU | `ANY /health/ready`<br>`ANY /health/live` | K8 | Connection line on the welcome screen | None | 1, M01 | API stopped: clear message, no crash | Planned | — |

## B. Account and sign-in

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| B01 | Sign in: "Sign in", code, "Use a recovery code", "Use my authenticator app", help "I cannot sign in" | `/sign-in` | All | `POST /auth/sign-in`<br>`GET /auth/csrf`<br>`GET /me` | K1 K4 K8 K9 | The phone's own browser opens our sign-in page; the app gets a one-time code (PKCE), never the password | Standard sign-in server, bearer access, see 09 | 2, M02 | All five kinds of refusal behave as on the web; a stolen code without its proof key is refused | Planned | — |
| B02 | "Accept invitation": name and password, or joining with an existing account | `/invitation` | PU, All | `POST /auth/accept-invitation` | K5 K8 K9 | Link opens the secure browser page, then the app signs in | None | 2, M02 | Works once and for 3 days; expired link gives the same answer as on the web | Planned | — |
| B03 | Finish a sign-in reset: "Save and sign in" | `/reset` | PU | `POST /auth/finish-reset` | K5 K8 K9 | Secure browser page | None | 2, M02 | All sessions of this person end, also in the app | Planned | — |
| B04 | Two-step sign-in: "Start", setup key, "Turn on", recovery codes, "I have saved them" | `/account` | All | `POST /auth/two-steps/begin`<br>`POST /auth/two-steps/finish` | K1 K4 K8 K9 | Secure browser page, with a button that opens the authenticator app on the same phone | Small change to the page | 2, M02 | Recovery codes are shown once and never reach the app | Planned | — |
| B05 | "Change password" | `/account` | All | `POST /auth/change-password` | K1 K5 K8 K9 | Secure browser page | None | 2, M02 | All other devices are signed out | Planned | — |
| B06 | "Sign out", "Sign out on all devices" | Menu, `/account` | All | `POST /auth/sign-out`<br>`POST /auth/sign-out-everywhere` | K1 K9 | Native buttons; the app also deletes its keys | Ends the app's tokens together with the session | 2, M02 | After sign-out the old token gets 401, and nothing is left on the phone | Planned | — |
| B07 | Who am I: name, email, role, duties, two-step state, menu for this role | `/account`, menu | All | `GET /me` | K1 K2 | Account screen and role menu | None | 2, M03 | Each of the 11 workspaces shows exactly the pages of the web menu | Planned | — |
| B08 | Switch organization: "Working in" | `/account` | All | `POST /me/active-organization` | K1 K3 | Switcher in the menu; all screens are emptied first | None | 2, M03 | No record of the earlier organization stays visible | Planned | — |
| B09 | Unfinished setup, ended session, no answer: "Sign in", "Try again" | Every page | All | `GET /me` | K1 K4 | Same four states as native screens | None | 2, M03 | 401, 403, 404 and 503 each lead to the right screen | Planned | — |
| B10 | Technical check that an address is closed (no page) | None | All | `GET /foundation/protected` | K1 | None: it is no function for people | None | None | Stays covered by backend tests | Planned | — |

## C. Home, notices and work

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| C01 | Dashboard: "Waiting for you" and "Overview", up to 30 kinds of tiles, "Check a patient's cover" | `/home` | FD ID BI CA IA CR SO AU | `GET /dashboard` | K1 K2 K3 K14 | Role dashboard with cards; charts only where a tile has parts | None | 2, M03 | Numbers equal the website for the same person at the same moment | Planned | — |
| C02 | Notices: "New for you", open and mark as read, "Show all" | `/claims`, `/authorizations` | ID BI CA IA CR SO AU | `GET /notices`<br>`POST /notices/{id}/read` | K1 K2 K3 | Bell with a list | None | 2, M03 | Reading one marks it for the whole organization, as today | Planned | — |
| C03 | All work: three views, kind, search, pages "Previous" and "Next" | `/work` | FD ID BI CA | `GET /work` | K1 K2 K3 K14 | List of cards with filters | None | 2, M03 | Same order and same number of entries as on the web | Planned | — |
| C04 | "Take", "Hand over", "Give back", "Pass to" | `/work` | FD ID BI CA | `GET /work/colleagues/{kind}`<br>`POST /work/{kind}/{id}/take`<br>`POST /work/{kind}/{id}/give-back`<br>`POST /work/{kind}/{id}/pass` | K2 K3 K5 K9 | Actions on the card | None | 2, M03 | Taking never blocks a colleague; two people at once behave as on the web | Planned | — |

## D. Checking cover (clinic)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| D01 | Check one service: "Check", answer yes, no or unknown | `/coverage` | FD ID CA | `GET /eligibility/insurers`<br>`POST /eligibility/checks` | K2 K3 K5 K8 K9 K14 | Form with the phone's date picker | None | 3, M05 | A wrong birth date says only "cannot confirm"; too many checks are refused | Planned | — |
| D02 | All eye care benefits of one confirmed patient: yearly limit, price limit, share, what is left | `/coverage` | FD ID CA | `POST /eligibility/benefits` | K2 K3 K4 K8 K9 K14 | Cards by kind of service, with bars for what is left | None | 3, M06 | Every amount equals the website; needs two-step sign-in | Planned | — |
| D03 | From the answer: "Start a visit", "Start a claim", "Ask for authorization" | `/coverage` | FD ID CA | `POST /visits`<br>`POST /claims` | K2 K3 K5 K7 | Buttons below the answer; claim in M08, request in M07 | None | 3, M05 | Pressing twice creates one record | Planned | — |

## E. Visits and cost estimates (clinic)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| E01 | All visits with search | `/visits` | FD ID CA | `GET /visits` | K2 K3 | List of cards | None | 3, M05 | Same entries as on the web; says when only the newest 200 are loaded | Planned | — |
| E02 | One visit: next step, facts, cover, requests, claim | `/visits/[id]` | FD ID CA | `GET /visits/{id}`<br>`GET /visits/{id}/services` | K2 K3 K14 | One screen with sections; two columns on a tablet | None | 3, M05 | Front desk sees no reason and no link to a request or claim | Planned | — |
| E03 | Services of the visit: choose, quantity, own price, eye, "Add another service", "Remove", "Referral (optional)", "Save" | `/visits/[id]` | FD ID CA | `POST /visits/{id}/content` | K2 K3 K5 K6 | One service at a time in a bottom sheet | None | 3, M05 | An outdated version gets 409 and nothing typed is lost | Planned | — |
| E04 | "Check cover again" | `/visits/[id]` | FD ID CA | `POST /visits/{id}/check` | K2 K5 K6 K8 K9 | Button with result | None | 3, M05 | The patient sees the new question under "Who asked" | Planned | — |
| E05 | "Ask the insurer" for the chosen services, reason, late reason | `/visits/[id]` | ID CA | `POST /visits/{id}/authorizations` | K2 K3 K5 K7 K9 | Form with ticks | None | 4, M07 | One request even when pressed twice | Planned | — |
| E06 | "Prepare the claim", "Take over again", "Open the claim" | `/visits/[id]` | ID CA | `POST /visits/{id}/claim` | K2 K3 K5 K12 | Buttons in the claim section | None | 4, M08 | Services and approvals arrive in the draft as on the web | Planned | — |
| E07 | "Close this visit" | `/visits/[id]` | FD ID CA | `POST /visits/{id}/close` | K2 K5 K6 K9 K12 | Button behind a question | None | 3, M05 | Cannot be undone, and says so | Planned | — |
| E08 | Cost estimate: "Make the estimate", a second choice, earlier estimates | `/visits/[id]/quotation` | FD ID CA | `GET /visits/{id}/quotations`<br>`POST /visits/{id}/quotations` | K2 K4 K5 K6 K8 K9 | Two choices as cards to swipe; side by side on a tablet | None | 3, M06 | Amounts equal the website to the kobo | Planned | — |
| E09 | "The patient agrees", "The patient chooses this" | `/visits/[id]/quotation` | FD ID CA | `POST /visits/{id}/quotations/{quotationId}/choose` | K2 K4 K5 K12 | Button behind a question | None | 3, M06 | An ended estimate cannot be chosen | Planned | — |
| E10 | "Print" the estimate | `/visits/[id]/quotation` | FD ID CA | None | K14 | Android's own print screen | None | 3, M06 | The paper says "estimate, no promise"; no copy stays on the phone | Planned | — |

## F. Authorization before treatment (clinic and insurer)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| F01 | All requests with search, status and waiting time | `/authorizations` | ID CA IA CR AU | `GET /authorizations` | K2 K3 K13 | List of cards | None | 4, M07 | Same entries as on the web | Planned | — |
| F02 | One request: code, clock, services, overlaps, decisions, history | `/authorizations/[id]` | ID CA IA CR AU | `GET /authorizations/{id}` | K2 K3 K13 K14 | One screen with sections | None | 4, M07 | The clinic cannot notice an open second approval | Planned | — |
| F03 | New request from a cover check: "Send to the insurer" | `/authorizations/new/[check]` | ID CA | `GET /authorizations/services/{checkId}`<br>`POST /authorizations` | K2 K3 K5 K7 K9 | Form in steps | None | 4, M07 | Urgent care text stands first; one request when pressed twice | Planned | — |
| F04 | "Send answer" to a question | `/authorizations/[id]` | ID CA | `POST /authorizations/{id}/answer` | K2 K5 K6 K9 | Answer form | None | 4, M07 | The clock continues where it stopped | Planned | — |
| F05 | "Note the treatment", "This note is a mistake" | `/authorizations/[id]` | ID CA | `POST /authorizations/{id}/treated`<br>`POST /authorizations/{id}/treated/{noteId}/revoke` | K2 K5 K9 K12 | Form and button | None | 4, M07 | "No answer" can be chosen only when the time is over | Planned | — |
| F06 | Files: "Add a document", "Scan now", "Remove", open | `/authorizations/[id]` | ID CA CR | `POST /authorizations/{id}/files`<br>`POST /authorizations/{id}/files/{fileId}/scan`<br>`GET /authorizations/{id}/files/{fileId}/content`<br>`DELETE /authorizations/{id}/files/{fileId}` | K2 K3 K5 K8 K11 | Camera, picture or file; opens inside the app | None | 4, M07 | Without a scan the file stays locked; nothing stays on the phone | Planned | — |
| F07 | "Cancel this request" | `/authorizations/[id]` | ID CA | `POST /authorizations/{id}/cancel` | K2 K5 K6 K9 K12 | Button behind a question | None | 4, M07 | The benefit is free again | Planned | — |
| F08 | "Take this request", "Hand back to the queue" | `/authorizations/[id]` | CR IA | `POST /authorizations/{id}/take`<br>`POST /authorizations/{id}/release` | K2 K3 K5 K6 K9 | Buttons | None | 4, M07 | Only one reviewer holds it | Planned | — |
| F09 | "Send question" to the clinic | `/authorizations/[id]` | CR | `POST /authorizations/{id}/ask` | K2 K5 K6 K9 | Form | None | 4, M07 | The clock rests | Planned | — |
| F10 | "Record decision" for each service, with the plan's most and an explanation | `/authorizations/[id]` | CR | `POST /authorizations/{id}/decisions` | K2 K3 K5 K6 K9 K10 K12 | Decision screen, one service below the other | None | 4, M07 | The server refuses more than is left; the app calculates nothing itself | Planned | — |
| F11 | Second approval: "I agree", "Send it back" | `/authorizations/[id]` | CR | `POST /authorizations/{id}/confirm` | K2 K5 K6 K9 K10 K13 | Two buttons and a reason | None | 4, M07 | The first reviewer cannot confirm | Planned | — |
| F12 | "Take the approval back", "I agree, take it back", "Keep the approval" | `/authorizations/[id]` | CR | `POST /authorizations/{id}/withdraw`<br>`POST /authorizations/{id}/withdraw/answer` | K2 K5 K6 K9 K10 K12 K13 | Panel for reviewers | None | 4, M07 | What two approved, two take back | Planned | — |

## G. Claims (clinic)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| G01 | All claims: search, status, order, pages | `/claims` | ID BI CA IA CR SO AU | `GET /claims` | K2 K3 | List of cards | None | 4, M08 | Same entries and order as on the web | Planned | — |
| G02 | One claim: state, versions, decisions, payments, history | `/claims/[id]` | ID CA IA CR SO AU | `GET /claims/{id}` | K2 K3 K13 K14 | One screen with sections | None | 4, M08 | Old versions stay readable | Planned | — |
| G03 | Services of the draft: code, text, quantity, price, eye, authorization, note, "Save" | `/claims/[id]` | ID CA | `POST /claims/{id}/content` | K2 K3 K5 K6 | Bottom sheet for each service | None | 4, M08 | After sending, nothing can be changed | Planned | — |
| G04 | Documents: "Add a document", "Scan now", "Remove", open | `/claims/[id]` | ID CA; reading also IA CR SO AU | `POST /claims/{id}/documents`<br>`POST /claims/{id}/documents/{documentId}/scan`<br>`GET /claims/{id}/documents/{documentId}/content`<br>`DELETE /claims/{id}/documents/{documentId}` | K2 K3 K5 K8 K11 | Same file part as F06 | None | 4, M08 | PDF, JPG and PNG up to 10 MB; a wrong type is refused by the server | Planned | — |
| G05 | Authorizations of the claim: "Use for this claim", "Remove from this claim" | `/claims/[id]` | ID CA | `GET /claims/{id}/authorizations`<br>`POST /claims/{id}/authorization` | K2 K3 K5 K6 K9 | Section with a choice | None | 4, M08 | One authorization belongs to one claim | Planned | — |
| G06 | "Is this claim complete?" | `/claims/[id]` | ID CA | `GET /claims/{id}/readiness` | K2 K3 | Checklist above the send button | None | 4, M08 | Advises only; the same gaps as on the web | Planned | — |
| G07 | "Submit to the insurer", also as an answer to a question | `/claims/[id]` | ID CA | `POST /claims/{id}/submit` | K2 K3 K5 K6 K9 | Button below the checklist | None | 4, M08 | Sent once; the version is then fixed | Planned | — |
| G08 | "Cancel this claim" | `/claims/[id]` | ID CA | `POST /claims/{id}/cancel` | K2 K5 K6 K9 K12 | Button behind a question | None | 4, M08 | Only a draft | Planned | — |
| G09 | "Accept" a partly approved amount | `/claims/[id]` | ID BI CA | `POST /claims/{id}/accept` | K2 K5 K6 K9 K12 | Button behind a question | None | 4, M08 | The clinic can then no longer appeal | Planned | — |
| G10 | "Appeal" | `/claims/[id]` | ID CA | `POST /claims/{id}/appeal` | K2 K5 K6 K9 | Form | None | 4, M08 | A different reviewer must decide | Planned | — |

## H. Claims review and computer help (insurer)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| H01 | "Take this claim", "Hand back to the queue" | `/claims/[id]` | CR IA | `POST /claims/{id}/take`<br>`POST /claims/{id}/release` | K2 K3 K5 K6 K9 | Buttons | None | 5, M09 | Own child and earlier decision: refused | Planned | — |
| H02 | "Send question" to the clinic | `/claims/[id]` | CR | `POST /claims/{id}/ask` | K2 K5 K6 K9 | Form | None | 5, M09 | State changes for both sides | Planned | — |
| H03 | "Record decision": amount for each service, main reason, explanation | `/claims/[id]` | CR | `POST /claims/{id}/decisions` | K2 K3 K5 K6 K9 K10 K12 | Decision screen; on a tablet beside the document | None | 5, M09 | Strong hints must be answered first; the server keeps all limits | Planned | — |
| H04 | Second approval: "I agree", "Send it back" | `/claims/[id]` | CR | `POST /claims/{id}/confirm` | K2 K5 K6 K9 K10 K13 | Two buttons and a reason | None | 5, M09 | The first reviewer cannot confirm | Planned | — |
| H05 | Hints "Worth a closer look", with strength and "Open the other claim" | `/claims/[id]` | CR AU | `GET /claims/{id}/hints` | K2 K3 | Cards; never a colour that accuses | None | 5, M09 | Says that hints can be wrong; the learned score counts as weak | Planned | — |
| H06 | Answer a hint: "Save answer" | `/claims/[id]` | CR | `POST /claims/{id}/hints/{hintId}/answer` | K2 K5 K9 | Form in the card | None | 5, M09 | Only the reviewer who holds the claim | Planned | — |
| H07 | "Check again" after a failed check | `/claims/[id]` | CR | `POST /claims/{id}/hints/retry` | K2 K5 | Button | None | 5, M09 | The claim can be worked on meanwhile | Planned | — |
| H08 | Document reading beside the claim: page, quote, "Save correction" | `/claims/[id]` | CR; reading also AU | `POST /claims/{id}/readings/{valueId}/correction` | K2 K5 K9 K11 | Value cards; on a tablet beside the document | None | 5, M09 | Differences are marked with words and not only with colour | Planned | — |
| H09 | Summary: "Prepare summary", "Prepare again", "Sources: the facts behind it", origin | `/claims/[id]` | CR; reading also AU | `GET /claims/{id}/summary`<br>`POST /claims/{id}/summary` | K2 K5 K9 K14 | Section with sources that can be opened | None | 5, M09 | Every sentence has a source; it never says what to decide; model off by default | Planned | — |

## I. Simulated payments (insurer)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| I01 | Ready to pay: "Prepare payment" | `/payments` | SO | `GET /settlements/payable`<br>`POST /settlements` | K2 K3 K5 K7 K9 K10 | List with a button | None | 5, M10 | A reviewer of the claim cannot pay it | Planned | — |
| I02 | All payments and their state | `/payments` | SO IA AU | `GET /settlements` | K2 K3 | List of cards | None | 5, M10 | Every screen says "pretend money" | Planned | — |
| I03 | "Authorize", "Try again" | `/payments` | SO | `POST /settlements/{id}/authorize` | K2 K5 K7 K9 K10 K12 | Button behind a question and the phone's lock | None | 5, M10 | The officer who prepared it is refused, also by the server | Planned | — |
| I04 | "Cancel" a prepared payment | `/payments` | SO | `POST /settlements/{id}/cancel` | K2 K5 K9 | Button | None | 5, M10 | The claim returns to its earlier state | Planned | — |
| I05 | "Ask what happened" after a lost answer | `/payments` | SO | `POST /settlements/{id}/check` | K2 K5 K7 K9 | Button | None | 5, M10 | Never paid twice, also when the phone loses its connection | Planned | — |
| I06 | "Take this payment back", "Prepare reversal" with a reason | `/payments` | SO | `POST /settlements/{id}/reverse` | K2 K5 K9 K10 | Form | None | 5, M10 | A second officer must authorize it | Planned | — |
| I07 | Ledger with sums and "balanced" | `/payments` | SO IA AU | `GET /ledger` | K2 K3 | Sums and a list | None | 5, M10 | Adds up to 0.00 | Planned | — |
| I08 | "Compare now" with the payment service | `/payments` | SO | `POST /reconciliations` | K2 K5 K9 | Button and result | None | 5, M10 | Shows each kind of difference | Planned | — |

## J. Insurers outside ZubeClaim (clinic)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| J01 | Answers written down | `/outside` | ID CA | `GET /outside-records` | K2 K3 | List of cards | None | 6, M11 | Always called "recorded by your clinic", never approved | Planned | — |
| J02 | Own list of outside insurers: "Add insurer", "Take off the list" | `/outside` | ID CA; changes only CA | `GET /outside-insurers`<br>`POST /outside-insurers`<br>`POST /outside-insurers/{id}/close` | K2 K5 K9 K12 | List with a form | None | 6, M11 | Only made-up names that start with ZC-Fictional | Planned | — |
| J03 | "Write down an answer", "Write it down": patient number, services, answer, way, times, reason | `/outside/new` | ID CA | `POST /outside-records` | K2 K3 K5 K7 K14 | Form in four steps | None | 6, M11 | Full names, birth dates and 11-digit numbers are refused | Planned | — |
| J04 | One record with facts and history | `/outside/[id]` | ID CA | `GET /outside-records/{id}` | K2 K3 K14 | One screen | None | 6, M11 | Facts cannot be edited | Planned | — |
| J05 | Proof: "Add a document", "Scan now", "Remove", open | `/outside/[id]` | ID CA | `POST /outside-records/{id}/files`<br>`POST /outside-records/{id}/files/{fileId}/scan`<br>`GET /outside-records/{id}/files/{fileId}/content`<br>`DELETE /outside-records/{id}/files/{fileId}` | K2 K3 K5 K8 K11 | Same file part as F06 | None | 6, M11 | Whoever adds proof cannot check the record | Planned | — |
| J06 | "I checked it, everything fits" | `/outside/[id]` | ID CA | `POST /outside-records/{id}/check` | K2 K5 K6 K9 K10 | Form | None | 6, M11 | The person who wrote it cannot check it | Planned | — |
| J07 | "Mark as doubtful" | `/outside/[id]` | ID CA | `POST /outside-records/{id}/doubt` | K2 K5 K6 K9 | Form | None | 6, M11 | Colleagues see it at once | Planned | — |
| J08 | "End this record" | `/outside/[id]` | ID CA | `POST /outside-records/{id}/end` | K2 K5 K6 K9 K12 | Form behind a question | None | 6, M11 | Stays readable | Planned | — |

## L. Money for clinics (billing)

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| L01 | A claim with amounts only, and "Accept" | `/claims/[id]` | BI | `GET /claims/{id}/money` | K2 K3 K14 | Own screen without services and reasons | None | 6, M12 | No medical text reaches the phone | Planned | — |
| L02 | Sums for insurers on ZubeClaim: age, differences, reasons, answer times | `/money` | BI | `GET /clinic-money` | K2 K3 K4 K13 K14 | Cards and a bar chart by age | None | 6, M12 | The three parts are never added together | Planned | — |
| L03 | Sums for insurers outside ZubeClaim | `/money` | BI | `GET /clinic-money/outside` | K2 K3 K4 K14 | Own tab | None | 6, M12 | Never added to the sums above | Planned | — |
| L04 | Single claims: "What differs", "Unpaid claims" | `/money/claims` | BI | `GET /clinic-money/claims` | K2 K3 K4 | Two lists with a filter | None | 6, M12 | Sums equal the overview to the kobo | Planned | — |
| L05 | Note money for claims: "Write it down", "I looked: this is another payment" | `/money/claims` | BI | `GET /clinic-money/received`<br>`POST /clinic-money/received` | K2 K3 K4 K5 K7 K9 | Form; the expected amount stands beside an empty field | None | 6, M12 | Never filled in; the same money twice is pointed out | Planned | — |
| L06 | "This is a mistake": "Take this note back" | `/money/claims` | BI | `POST /clinic-money/received/{id}/take-back` | K2 K4 K5 K9 | Form with a reason | None | 6, M12 | The note stays visible | Planned | — |
| L07 | Outside answers without a bill, and "Unpaid bills" | `/money/outside` | BI | `GET /clinic-money/outside/records` | K2 K3 K4 K14 | Two lists | None | 6, M12 | Shows the bill, the named and the expected amount | Planned | — |
| L08 | "Note the bill": "Note this bill" | `/money/outside` | BI | `POST /clinic-money/outside/bills` | K2 K3 K4 K5 K7 K9 | Form | None | 6, M12 | Not before the day of care; one bill for each answer | Planned | — |
| L09 | "Every noted bill", and taking one back | `/money/outside` | BI | `GET /clinic-money/outside/bills`<br>`POST /clinic-money/outside/bills/{id}/take-back` | K2 K3 K4 K5 K9 | List with a form | None | 6, M12 | Refused while money is noted for it | Planned | — |
| L10 | Note money for bills, and take it back | `/money/outside` | BI | `GET /clinic-money/outside/received`<br>`POST /clinic-money/outside/received`<br>`POST /clinic-money/outside/received/{id}/take-back` | K2 K3 K4 K5 K7 K9 | Same form as L05 | None | 6, M12 | The bills can never be more than the money | Planned | — |

## P. Insurer administration

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P01 | Plans with versions, benefits and services | `/coverage` | IA; reading also CR SO AU | `GET /plans` | K2 K3 | Plan, then version, then service; a wide table on a tablet | None | 7, M13 | Every setting of the web table can be read. Settlement officers can open this page on the web without a menu entry; the app does the same | Planned | — |
| P02 | "Add a plan": "Add plan" | `/coverage` | IA | `POST /plans` | K2 K5 K9 | Form | None | 7, M13 | Same checks as on the web | Planned | — |
| P03 | "Add a version": "Add version", dates and yearly limit | `/coverage` | IA | `POST /plans/{id}/versions` | K2 K5 K9 | Form | None | 7, M13 | Overlapping dates are refused | Planned | — |
| P04 | "Add a benefit": "Add benefit" with 11 settings, and removing one | `/coverage` | IA | `POST /plan-versions/{id}/benefits`<br>`DELETE /plan-versions/{id}/benefits/{benefitId}` | K2 K3 K5 K9 | Form in three steps, with a plain summary before saving | None | 7, M13 | All 11 settings can be entered; only in a draft | Planned | — |
| P05 | "Add a service": "Add service" with 12 settings, and removing one | `/coverage` | IA | `POST /plan-versions/{id}/services`<br>`DELETE /plan-versions/{id}/services/{serviceId}` | K2 K3 K5 K9 | Form in three steps | None | 7, M13 | All 12 settings can be entered; only in a draft | Planned | — |
| P06 | "Copy from another version": "Copy" | `/coverage` | IA | `POST /plan-versions/{id}/copy` | K2 K5 K9 | Choice | None | 7, M13 | Only into an empty draft | Planned | — |
| P07 | "Publish", with the list of limits that would start again | `/coverage` | IA | `GET /plan-versions/{id}/restarts`<br>`POST /plan-versions/{id}/publish` | K2 K3 K5 K9 K12 | Own screen with the list first | None | 7, M13 | Cannot be published without reading the list | Planned | — |
| P08 | Clinics: contracts, "Add a contract": "Add contract", "Set last day" | `/coverage` | IA; reading also CR SO AU | `GET /contracts`<br>`GET /providers`<br>`POST /contracts`<br>`PATCH /contracts/{id}` | K2 K3 K5 K9 | List with forms | None | 7, M13 | An ended contract closes at once | Planned | — |
| P09 | Members: list, "Add a member": "Add member" | `/coverage` | IA; reading also CR SO AU | `GET /insured-members`<br>`POST /insured-members`<br>`GET /insured-members/{id}` | K2 K3 K5 K9 K14 | List with search | None | 7, M13 | Made-up names only | Planned | — |
| P10 | "Enroll a member": "Enroll", and "Set last day" of an enrollment | `/coverage` | IA; reading also CR SO AU | `GET /enrollments`<br>`POST /enrollments`<br>`PATCH /enrollments/{id}` | K2 K3 K5 K9 | Form | None | 7, M13 | Overlaps are refused | Planned | — |
| P11 | Members who can sign in: "Invite", "Send link", "End access" | `/account` | IA | `POST /insured-members/{id}/account`<br>`DELETE /insured-members/{id}/account` | K2 K5 K9 K12 | List with forms | None | 7, M13 | The app never shows the invitation link | Planned | — |
| P12 | Parents and guardians: "Link a parent or guardian to a child", "Link them", "End this link" | `/account` | IA | `GET /guardian-links`<br>`POST /guardian-links`<br>`POST /guardian-links/{id}/end` | K2 K3 K4 K5 K9 K12 | List with a form | None | 7, M13 | Nothing is chosen beforehand; ends on the 18th birthday | Planned | — |
| P13 | Setting: amount from which two reviewers are needed | `/account` | IA | `GET /insurer-settings/second-approval`<br>`POST /insurer-settings/second-approval` | K2 K5 K9 | Form | None | 7, M13 | Applies to new decisions | Planned | — |
| P14 | Setting: how long an approval is good | `/account` | IA | `GET /insurer-settings/authorization-days`<br>`POST /insurer-settings/authorization-days` | K2 K5 K9 | Form | None | 7, M13 | 7 to 90 days | Planned | — |
| P15 | Setting: time to answer, and days for late requests | `/account` | IA | `GET /insurer-settings/answer-time`<br>`POST /insurer-settings/answer-time` | K2 K5 K9 | Form | None | 7, M13 | 1 to 24 hours and 2 to 30 days | Planned | — |

## Q. Staff of an organization

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Q01 | Staff list, "Suspend", "Restore" | `/account` | CA IA PO | `GET /organizations/{id}/staff`<br>`PATCH /organizations/{id}/staff/{membershipId}` | K2 K3 K4 K5 K9 | List with actions | None | 7, M14 | Access ends at the next request, also in the app | Planned | — |
| Q02 | "Send invitation" with role and duties | `/account` | CA IA PO | `POST /organizations/{id}/invitations` | K2 K4 K5 K9 | Form | None | 7, M14 | No role is chosen beforehand | Planned | — |
| Q03 | "Reset sign-in" | `/account` | CA IA PO | `POST /organizations/{id}/staff/{membershipId}/reset-sign-in` | K2 K4 K5 K9 K12 | Button behind a question | None | 7, M14 | Some people cannot be reset by their administrator, as today | Planned | — |
| Q04 | "Change duties": "Save duties" of a colleague | `/account` | CA | `PATCH /organizations/{id}/staff/{membershipId}` | K2 K4 K5 K9 | Ticks with an explanation | None | 7, M14 | Nobody is left who can send claims: refused | Planned | — |
| Q05 | "Save my duties" | `/account` | CA | `POST /me/duties` | K2 K4 K5 K9 | Ticks | None | 7, M14 | Recorded in the activity | Planned | — |
| Q06 | Own organization: read and rename (an API function without a page) | None | CA IA PO | `GET /organizations`<br>`GET /organizations/{id}`<br>`PATCH /organizations/{id}` | K2 K3 K5 K9 | None, as on the web. Can be added if the owner wishes | None | None | Parity means the same as the website | Planned | — |

## R. Questions and activity

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| R01 | Ask for totals in own words: "Ask" | `/questions` | CA IA AU | `POST /questions` | K2 K3 K5 K8 K14 | Text field, also with the phone's keyboard dictation | None | 7, M14 | Not understood: it says so and does not guess | Planned | — |
| R02 | Choose from the list: "Show" | `/questions` | CA IA AU | `POST /questions/measure` | K2 K3 K5 K14 | Two lists | None | 7, M14 | 9 totals and 7 periods | Planned | — |
| R03 | Activity: area, "Show older" | `/audit` | CA IA AU PO | `GET /audit` | K2 K3 K14 | List that loads more | None | 7, M14 | No medical details; cannot be changed | Planned | — |

## S. Platform operator

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| S01 | Organizations, totals and system health | `/platform` | PO | `GET /platform` | K2 K4 K14 | Cards and a list | None | 7, M14 | Never shows members, claims or documents | Planned | — |
| S02 | Waiting and answered requests for access, warning about similar names | `/platform` | PO | `GET /platform/access-requests` | K2 K4 K14 | Two lists | None | 7, M14 | Typed text is never a link | Planned | — |
| S03 | "Approve" with how it was checked | `/platform` | PO | `POST /platform/access-requests/{id}/approve` | K2 K4 K5 K9 K12 | Form behind a question | None | 7, M14 | Nothing is chosen beforehand | Planned | — |
| S04 | "Refuse request" with a reason | `/platform` | PO | `POST /platform/access-requests/{id}/refuse` | K2 K4 K5 K9 K12 | Form behind a question | None | 7, M14 | Nobody is told automatically | Planned | — |
| S05 | "Suspend", "Restore" an organization | `/platform` | PO | `POST /platform/organizations/{id}/status` | K2 K4 K5 K9 K12 | Button behind a question and the phone's lock | None | 7, M14 | All its staff lose access at the next request | Planned | — |
| S06 | "Reset administrator" | `/platform` | PO | `POST /platform/organizations/{id}/reset-administrator` | K2 K4 K5 K9 K12 | Button behind a question and the phone's lock | None | 7, M14 | Only the only administrator | Planned | — |
| S07 | "Nobody has joined": "Send a new invitation" | `/platform` | PO | `POST /platform/organizations/{id}/invitation` | K2 K4 K5 K9 K12 | Form | None | 7, M14 | Earlier links stop working | Planned | — |
| S08 | "Add an organization": "Add" | `/platform` | PO | `POST /organizations` | K2 K4 K5 K9 | Form | None | 7, M14 | Needs a recorded verification | Planned | — |

## T. Insured member, parent and guardian

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| T01 | Own cover: plan, yearly limit, benefits, what is left, services | `/my` | ME | `GET /my/coverage` | K3 K4 K14 | Card for each plan, bars for what is left | None | 3, M04 | Every amount equals the website | Planned | — |
| T02 | Own claims | `/my` | ME | `GET /my/claims` | K3 K4 K13 | List of cards | None | 3, M04 | Member words for each state | Planned | — |
| T03 | One claim: services, decisions, payments, steps | `/my/claims/[id]` | ME | `GET /my/claims/{id}` | K3 K4 K13 K14 | One screen with a timeline | None | 3, M04 | Hidden steps stay hidden | Planned | — |
| T04 | "Appeal" | `/my/claims/[id]` | ME | `POST /my/claims/{id}/appeal` | K3 K4 K5 K6 K9 | Form | None | 3, M04 | Until a payment is prepared | Planned | — |
| T05 | Requests before treatment: "Asked before treatment" | `/my` | ME | `GET /my/authorizations` | K3 K4 K13 K14 | Cards with the code | None | 3, M04 | The clinic's medical reason is not shown | Planned | — |
| T06 | Cost estimates | `/my` | ME | `GET /my/quotations` | K3 K4 | Cards | None | 3, M04 | Says "estimate, no promise" | Planned | — |
| T07 | "Who asked about this cover" | `/my` | ME | `GET /my/cover-checks` | K3 K4 | List | None | 3, M04 | 12 months; clinic names, no staff names | Planned | — |
| T08 | "My children" | `/my` | GU | `GET /my/children` | K3 K4 | List; empty: nothing is shown | None | 3, M04 | Only linked children under 18 | Planned | — |
| T09 | A child's cover, claims, requests, estimates and who asked | `/my/children/[child]`, `/my/children/[child]/claims/[id]` | GU | `GET /my/children/{childId}/coverage`<br>`GET /my/children/{childId}/claims`<br>`GET /my/children/{childId}/claims/{id}`<br>`GET /my/children/{childId}/authorizations`<br>`GET /my/children/{childId}/quotations`<br>`GET /my/children/{childId}/cover-checks` | K3 K4 K13 K14 | Same screens with the child's name on top of each | None | 3, M04 | After the 18th birthday: not found, also with an open app | Planned | — |
| T10 | "Appeal" for a child | `/my/children/[child]/claims/[id]` | GU | `POST /my/children/{childId}/claims/{id}/appeal` | K3 K4 K5 K6 K9 | Form | None | 3, M04 | History says "by a parent or guardian" | Planned | — |

## U. On every page

| ID | Feature | Website | Roles | API | Controls | In the app | Backend change | Stage, part | Accepted when | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| U01 | Questions before final steps: "Are you sure?", "Go back" | Every page | All | None | K12 | Native question with the same words | None | 1, M01 | Back button and tapping outside mean no | Planned | — |
| U02 | Loading, empty, problem and "saved" messages | Every page | All | None | K14 | Four shared parts | None | 1, M01 | Never shows success before the server confirms | Planned | — |
| U03 | Keyboard, screen reader, large text, five screen widths | Every page | All | None | None needed | TalkBack, text up to 200%, phone and tablet | None | 1, M01 | Checked again at every step and in M16 | Planned | — |
| U04 | "Fictional data only" and "pretend money" labels | Every page | All | None | K14 | Same labels | None | 1, M01 | On every signed-in screen | Planned | — |

## Features for each part

| Stage, part | Features | Number |
|---|---|---|
| 1, M01 | A01, A02, A05, U01, U02, U03, U04 | 7 |
| 2, M02 | A03, A04, B01, B02, B03, B04, B05, B06 | 8 |
| 2, M03 | B07, B08, B09, C01, C02, C03, C04 | 7 |
| 3, M04 | T01, T02, T03, T04, T05, T06, T07, T08, T09, T10 | 10 |
| 3, M05 | D01, D03, E01, E02, E03, E04, E07 | 7 |
| 3, M06 | D02, E08, E09, E10 | 4 |
| 4, M07 | E05, F01, F02, F03, F04, F05, F06, F07, F08, F09, F10, F11, F12 | 13 |
| 4, M08 | E06, G01, G02, G03, G04, G05, G06, G07, G08, G09, G10 | 11 |
| 5, M09 | H01, H02, H03, H04, H05, H06, H07, H08, H09 | 9 |
| 5, M10 | I01, I02, I03, I04, I05, I06, I07, I08 | 8 |
| 6, M11 | J01, J02, J03, J04, J05, J06, J07, J08 | 8 |
| 6, M12 | L01, L02, L03, L04, L05, L06, L07, L08, L09, L10 | 10 |
| 7, M13 | P01, P02, P03, P04, P05, P06, P07, P08, P09, P10, P11, P12, P13, P14, P15 | 15 |
| 7, M14 | Q01, Q02, Q03, Q04, Q05, R01, R02, R03, S01, S02, S03, S04, S05, S06, S07, S08 | 16 |
| None | B10, Q06 | 2 |

## Only on the computer, not on the website
These are commands for whoever runs the system. They are not part of parity and stay on the computer: switching the language model on and off, starting the scanner and the reader, reading invitation files, setting up the database, backups, scans.
