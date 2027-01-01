# ZubeClaim AI: implementation guide and history
This file is for whoever continues the work: the owner, a developer or an AI coding assistant. It explains how the project works, what happened so far, what went wrong and how it was fixed.

Last updated: 1 January 2027, after the plan for Phase 09 was accepted. It holds no passwords, keys or private details, and must stay that way because the repository is public.

**Contents:** [1 Start here](#1-start-here) · [2 Where things stand](#2-where-things-stand) · [3 Rules that never change](#3-rules-that-never-change) · [4 How it works](#4-how-it-works) · [5 Where things are](#5-where-things-are) · [6 Database](#6-database) · [7 Recipes](#7-recipes) · [8 Run and test](#8-run-and-test) · [9 History](#9-history-phase-by-phase) · [10 Mistakes and fixes](#10-mistakes-and-fixes) · [11 Open items](#11-open-items) · [12 Before Phase 09](#12-before-phase-09) · [13 Keeping this file true](#13-keeping-this-file-true)

## 1. Start here
**For an AI coding assistant, at the start of every session:**
1. Read [CLAUDE.md](CLAUDE.md). It holds the binding rules and wins over this file.
2. Read [PHASE-STATUS.md](PHASE-STATUS.md) to see which phase is authorized. If none is, do not build anything.
3. Read sections 2, 3, 10 and 11 of this file, then the documents named in the phase's prompt in [CLAUDE-CODE-PROMPTS.md](CLAUDE-CODE-PROMPTS.md).
4. Run `git status` and `git log --oneline -10`. Keep changes you did not make.
5. Tell the owner in a few lines what is done, what is open, and what you suggest.

**For the owner.** Each step is a separate message:

| To do this | Write |
|---|---|
| Continue after a break | Read CLAUDE.md, IMPLEMENTATION.md and PHASE-STATUS.md. Tell me where we are and what is open. Do not start new work yet. |
| Finish a part | I accept (name of the phase or part). |
| Start the next part | I approve the plan of stage 1 and authorize building it. |

Before accepting, try the result yourself, and ask for failed or skipped tests. Never accept because of a screenshot alone.

## 2. Where things stand
| Topic | State |
|---|---|
| Phases 00 to 08 | Accepted by the owner |
| Eye care upgrade, UX-01 design | Accepted by the owner. See [PHASE-STATUS.md](PHASE-STATUS.md) |
| UX-02, requests for access | Accepted by the owner. See [PHASE-STATUS.md](PHASE-STATUS.md) |
| EC-01a, eye care benefits | Accepted by the owner. See [PHASE-STATUS.md](PHASE-STATUS.md) |
| EC-01b, benefits before care | Accepted by the owner. See [PHASE-STATUS.md](PHASE-STATUS.md) |
| EC-01c, authorization before treatment | Accepted by the owner. See [PHASE-STATUS.md](PHASE-STATUS.md) |
| EC-02 S1, honest optical limits | Accepted by the owner. See [the report](evidence/ec-02-s1/verification-report.md) |
| EC-02 S2a, one visit | Accepted by the owner on 31 December 2026. See [the report](evidence/ec-02-s2a/verification-report.md) |
| EC-02 S2b, parents and guardians | Accepted by the owner on 31 December 2026. See [the report](evidence/ec-02-s2b/verification-report.md) |
| EC-02 S3, insurers outside ZubeClaim | Accepted by the owner on 31 December 2026. See [the report](evidence/ec-02-s3/verification-report.md) |
| EC-02 S4a, duties and one list of work | Accepted by the owner on 31 December 2026. See [the report](evidence/ec-02-s4a/verification-report.md) |
| EC-02 S4b, waiting times | Accepted by the owner on 31 December 2026. See [the report](evidence/ec-02-s4b/verification-report.md) |
| EC-02 S5, cost estimates | Accepted by the owner on 1 January 2027. See [the report](evidence/ec-02-s5/verification-report.md) |
| EC-02 S6a, money for clinics | Accepted by the owner on 1 January 2027. See [the report](evidence/ec-02-s6a/verification-report.md) |
| EC-02 S6b, money with outside insurers | Accepted by the owner on 1 January 2027. It is the last part of EC-02. See [the report](evidence/ec-02-s6b/verification-report.md) |
| Phase 09, Android app | **Plan accepted** on 1 January 2027, with the decisions N1 to N12. Nothing is built or installed. The work has eight stages; planning of stage 1 is authorized, building is not. See [evidence/phase-09](evidence/phase-09/README.md) |
| Phase 10, hardening and portfolio | Not started |
| Tests after EC-02 S6b | 808 passed, 0 failed, 0 skipped, in two complete clean builds of the same commit |
| Security scans | All 10 passed after EC-02 S6b; known exceptions are in `.trivyignore.yaml` and expire on 31 March 2027 |
| Checks on GitHub | Passed for S6b on commit `fb02212`. Passed for S6a on commit `06936b9`. Passed for S5 on commit `9090519`. Passed for S4b on commit `e304aff`. Passed for S4a on commit `89a29d5`, after one failure because a page was 2 pixels too wide (section 10). One earlier failure, for S2a, came from a browser test that went on too early (section 10) |
| Language model | Off by default. Live tests so far cost about 1.3 US cents |
| Published anywhere? | No. It runs only on the owner's computer |

## 3. Rules that never change
1. **People decide.** No program approves, refuses or pays. The background worker's database account cannot read or change a single table.
2. **Made-up data and pretend money only.**
3. **Everything is closed unless opened on purpose,** and access is checked in the API and again in the database.
4. **Nothing final is edited.** Corrections are new versions, new decisions or reversals.
5. **When unsure, say unknown, lock or ask back.** Never guess. This applies to coverage, virus scans, document reading, payments and questions.
6. **Secrets stay outside the project,** in a private folder. They never go into code, logs, prompts, the website or a chat.
7. **Phase gates.** The owner alone approves plans, building, acceptance, pushing to GitHub and spending money.
8. **Honest reports.** What did not run is reported as NOT RUN.
9. **Never touch the owner's other projects,** their containers, ports or data.

## 4. How it works
### The parts
| Part | Address on this computer | Job |
|---|---|---|
| Website, `frontend/server.mjs` | https://localhost:3071 | The only address a browser uses. Serves pages and forwards `/api` |
| API | 127.0.0.1:8071 | All rules and access checks. Also runs two background workers, and two clean-ups every hour |
| Document reader | 127.0.0.1:8072 | Reads documents and calculates the learned score, in a sealed container |
| Virus scanner | 127.0.0.1:8073 | ClamAV, started when needed |
| PostgreSQL | 127.0.0.1:5433 | All data except document files |

The numbers are fixed by ADR-014 in `config/local-ports.env`, and a test compares every file with that list.

### The four backend layers
Dependencies point inward, and `DependencyRuleTests` enforces it: Api → Infrastructure → Application → Domain.

| Layer | Contains |
|---|---|
| Domain | Pure rules: claim steps, coverage, money, hints, facts. No database, network or clock |
| Application | Interfaces and the data shapes that pages receive |
| Infrastructure | Database, encryption, scanner, reader, payments, language model |
| Api | Addresses, sign-in, limits, error answers |

### What happens to a request
1. The website checks the host name and forwards the call.
2. The API adds a request ID, writes a private log line, applies rate limits, and loads the session from the database.
3. The address's policy checks role and two-step sign-in. A change also needs an anti-forgery token.
4. The service opens an `ActorTransaction`, which tells PostgreSQL who is asking, for this transaction only.
5. Row-level security filters every table again.

### What happens to a claim
1. The clinic checks coverage. `CoverageEvaluator` answers covered, not covered or unknown.
2. The clinic opens a visit and chooses the services once. If the plan wants to agree first, it asks for an authorization. A reviewer answers, and an approval sets the benefit aside.
3. The clinic prepares the draft from the visit, with its services and authorizations, and adds documents. A claim without a visit also works. Each file is recognized by its first bytes, scanned, encrypted and locked until clean.
4. On submission, a database trigger adds a job to the work list.
5. `ClaimCheckWorker` has the documents read, compares them with the claim, and saves hints.
6. A reviewer takes the claim, asks questions or decides. Strong hints need an answer first. A summary is made only on request.
7. Above the limit, a second reviewer confirms.
8. Two officers pay. The ledger gets two entries that add up to zero.

All 26 allowed steps of a claim are in `ClaimState.cs`, and the 18 steps of a request before treatment are in `TreatmentAuthorization.cs`. The database checks them again.

### Beside the claim
These parts help people. None of them decides or pays.

| Part | What it does | Where its truth is |
|---|---|---|
| Waiting times | One clock for clinic and insurer. It rests while the clinic is asked | `answer_clock` |
| Cost estimate | What the patient would pay, with at most one other choice. Ends after 24 hours | The calculation of claims, through `quotation_facts` |
| "Is this claim complete?" | Lists gaps before sending | `ReadinessRules` |
| Families | A verified parent or guardian sees a child under 18 | `viewed_members` |
| Outside insurers | The clinic writes down an answer, and a colleague checks it | Only the clinic's own word |
| Duties and work | Front desk, insurance desk, billing, and one list of what to do next | `clinic_may`, `work_list` |
| Money for clinics | What is unpaid and how old, what arrived, what is missing. Insurers on and outside ZubeClaim are never added together | `clinic_money`, `outside_money` |

### The assistants
Six steps gather facts with exact code, and a seventh writes: orchestrator, eligibility, validation, documentation, documents, risk, writer. Only the writer may use a language model. `SummaryCheck` then tests every sentence against its facts. One bad sentence rejects the whole text, and after three tries the built-in summary is shown. Questions about totals go through `SafeQuestion`, a fixed list of nine totals and seven periods.

A live model needs three things: the owner's switch, the key file, and money left in the limits. The limits are 40 calls and 0.05 dollars in 24 hours, and 0.20 dollars in total.

## 5. Where things are
```
backend/src/       ZubeClaim.Domain, .Application, .Infrastructure, .Api
backend/tests/     all backend tests, one folder per topic; helpers in Support/
backend/tools/     ZubeClaim.DevTools: tables, demo data, language model limits and measurement
frontend/app/      pages and three style files; components/ shared parts, site/ for the public website;
                   lib/ API client, texts, menus, filters; public/ pictures; tests/
ai-services/       zubeclaim_ai/ the reader; training/ made-up data and evaluation;
                   models/ learned numbers and results; contract/ cases that C# and Python both check
infrastructure/    containers: database, scanner, reader and its door
config/            the port list
scripts/           setup, start, test, scan and the commit check
docs/              specifications 01 to 22
evidence/          a report and learning notes per phase; phase-00 is private and not in Git
.github/workflows/ checks on GitHub
```

| Looking for | File |
|---|---|
| Claim steps | `Domain/Claims/ClaimState.cs` |
| Claim actions | `Infrastructure/Claims/ClaimService.cs` |
| Benefits and what is left | `Domain/Coverage/PlanBenefit.cs`, `Domain/Claims/ClaimDecision.cs`, and the database functions `limit_room`, `benefit_room` and `use_benefit` |
| Pairs of glasses, the eye, renewals | `GlassesParts` and `RenewalCheck` in `PlanBenefit.cs`, `Eyes` in `ClaimContent.cs`, and the database functions `glasses_parts` and `eye_fits` |
| Authorization before treatment | `Domain/Authorizations/TreatmentAuthorization.cs`, `Infrastructure/Authorizations/AuthorizationService.cs`, and the database functions `active_holds`, `line_authorization` and `hold_benefit` |
| Visits | `Domain/Visits/Visit.cs`, `Infrastructure/Visits/VisitService.cs`, pages in `frontend/app/visits` |
| Which authorization a service uses | the database functions `line_authorizations` and `line_authorization` |
| Parents and guardians | `Domain/Organizations/GuardianLink.cs`, `Infrastructure/Organizations/GuardianService.cs`, the database functions `my_children`, `viewed_members` and `concerns_me`, and the pages in `frontend/app/my/children` |
| Waiting times, treated without an answer, files on requests, approvals taken back | `Domain/Authorizations/Waiting.cs`, `Infrastructure/Authorizations/WaitingService.cs`, `Api/Endpoints/WaitingEndpoints.cs`, and the database functions `answer_clock` and `answer_clocks` |
| Cost estimates | `Domain/Visits/Quotation.cs`, `Infrastructure/Visits/QuotationService.cs`, `frontend/app/visits/[id]/quotation`, and the database functions `care_facts` and `quotation_facts` |
| "Is this claim complete?" | `Domain/Claims/Readiness.cs`, `Infrastructure/Claims/ReadinessService.cs`, `frontend/app/claims/[id]/readiness.tsx` |
| Money for clinics | `Domain/Receipts` (`UnpaidClaims.cs`, `ReceivedPayment.cs`, `MoneyNote.cs`), `Infrastructure/Receipts/ClinicMoneyService.cs`, `frontend/app/money`, and the database function `clinic_money` |
| Money from outside insurers | `Domain/Outside/OutsideMoney.cs`, `Infrastructure/Receipts/OutsideMoneyService.cs`, `frontend/app/money/outside`, and the database function `outside_money` |
| Demo data | `backend/tools/ZubeClaim.DevTools`, one `Demo...` file per topic; what it holds is in docs/16 |
| Outside insurers | `Domain/Outside/OutsideRecord.cs`, `Infrastructure/Outside/OutsideRecordService.cs`, pages in `frontend/app/outside` and `frontend/app/work`, texts in `frontend/lib/outside-text.ts` |
| Duties of clinic staff | `Domain/Organizations/ClinicDuties.cs`, `Actor.RequireDuty`, the policies in `Api/Security/AuthorizationSetup.cs`, the database function `clinic_may`, and `frontend/lib/duty-text.ts` |
| List of work | `Domain/Work/WorkTask.cs`, `Infrastructure/Work/WorkService.cs`, the database function `work_list`, and `frontend/app/work` |
| Protection of uploaded files | `Infrastructure/Claims/ProtectedFiles.cs`, used by claims and outside answers; `frontend/components/files.tsx` |
| Coverage checks before care | `Infrastructure/Coverage/EligibilityService.cs`, database functions `coverage_facts` and `overview_services` |
| Payments and ledger | `Infrastructure/Settlements/SettlementService.cs` |
| Hint rules | `Domain/Intelligence/HintRules.cs`, and in Python `ai-services/training/rules.py` |
| Background work | `Infrastructure/Intelligence/ClaimChecker.cs`, `Infrastructure/Assistants/SummaryRunner.cs` |
| Instructions to the language model | `Infrastructure/Assistants/SummaryPrompt.cs` |
| The only code that calls the internet | `Infrastructure/Assistants/OpenRouterGateway.cs` |
| Roles and policies | `Domain/Organizations/Roles.cs`, `Api/Security/AuthorizationSetup.cs` |
| Member pages' data | `Infrastructure/Portals/MemberPortal.cs` and the `my_` database functions |
| Requests for access | `Domain/Organizations/AccessRequest.cs`, `Infrastructure/Organizations/AccessRequestService.cs`, `Api/Endpoints/AccessRequestEndpoints.cs` |
| Menus per role | `frontend/lib/navigation.ts` |
| Colours, type and shared styles | `frontend/app/globals.css`; rules in docs/17 |
| Links of the public website | `frontend/lib/site-links.ts` |
| Every API address with its access rule | `backend/tests/ZubeClaim.Tests/Security/access-rules.txt` |

Paths starting with a layer name are below `backend/src/ZubeClaim.`.

**Outside the project:** the private folder `~/.config/zubeclaim-ai` holds passwords, certificates, keys, invitations and encrypted documents. Connection settings are in .NET user-secrets. Never print, copy or commit any of it.

## 6. Database
Two databases: `zubeclaim` for trying things out and `zubeclaim_test` for automatic tests. Tables are in three schemas: `app`, `identity` (accounts and sessions) and `paysim` (the pretend payment company's own books). The full list is in [docs/07-DATABASE-DESIGN.md](docs/07-DATABASE-DESIGN.md).

| Account | Used by | Rights |
|---|---|---|
| `zubeclaim_admin` | Setup script only | Administrator. The API refuses to start with it |
| `zubeclaim_migrator` | Migrations and DevTools | Owns the tables |
| `zubeclaim_app` | The API | Reads and writes under row-level security, owns nothing |
| `zubeclaim_worker` | Background workers | No table rights. Can only call its prepared functions, named `worker_...`, `settle_call`, `clean_access_requests` and `release_lapsed_holds` |

Our triggers raise their own error codes:

| Code | Meaning |
|---|---|
| ZC001 | Something published would be changed |
| ZC002 | The yearly limit would be exceeded |
| ZC003 | A step of a claim, request or payment is not allowed, submitted content would be changed, or an authorization does not fit |
| ZC004 | The ledger does not balance |
| ZC005 | A strong hint has no answer yet |
| ZC006 | More than what is left of a benefit |

Migrations usually come in pairs: one creates the tables, the next adds rules, rights and functions. They only go forward. Never edit a migration that has been pushed; add a new one.

## 7. Recipes
### Add an API feature
1. Rules in Domain, use cases and data shapes in Application, database and outside access in Infrastructure.
2. In Api, add a class that implements `IEndpointModule`, register it in `Program.cs`, and give each address a policy. Without one it needs only a signed-in user, which is rarely enough.
3. Write its rule into `access-rules.txt`; `AccessRuleListTests` fails until you do.
4. Write the refusal tests first: not signed in, wrong role, wrong organization.
5. Never log request bodies, addresses, headers or exception messages.

### Add a table
0. **Read the generated migration.** The tool guesses. If a column disappears while another appears, it writes "rename" and mixes up their data.
1. Add a migration, turn on row-level security, and grant only the rights needed.
2. Read it through `ActorTransaction`. `RowSecurityTests` fails if a table in `app` has no rules.
3. Rehearse the migration from nothing and from the previous version, in a scratch database.

### Change a claim step
Change `ClaimState.cs`, add a migration for the database's copy of the rule, and update the text in `frontend/lib/claim-text.ts` and docs/04. Check what the clinic and the member may see.

### Change a step or rule of an authorization
The steps are in `TreatmentAuthorization.cs` and in the database function `guard_authorization_step`. What counts as set aside is only in `active_holds`; what a service of a claim may use is only in `line_authorization`. Texts and buttons are in `frontend/lib/authorization-text.ts`. Check that the clinic still cannot notice an open second approval, not even through an error or a missing button.

### Show something new to a member
Add it to a `my_` function in a new migration. Never give members access to a table. Ask whether a number could reveal something hidden.

### Change a money or benefit rule
Change `Naira`, `CoverageEvaluator` or `LineAllowance` and raise `RuleVersion`. The database has its own copy in `limit_room`, `benefit_room`, `use_benefit`, `hold_benefit` and `insurer_part`; change it in a new migration. Keep `Plans_without_benefits_calculate_exactly_as_before` and `Plans_without_the_new_settings_calculate_exactly_as_before` passing, and let the independent calculations in `BenefitLimitTests` and `OpticalCalculationTests` agree. Calculate each version of a claim on its own.

### Understand what is left of a benefit
1. `limit_room` looks at one limit alone. It adds up decisions and approvals of the same benefit code, or of a code it continues, inside the period. For a larger limit it also adds what the benefits below it used.
2. `benefit_room` joins the benefit with its larger limit. Every page, check and trigger asks this function.
3. `LineAllowance.WorkAll` divides what is left among the services of a claim: top to bottom, extras last. The triggers check the reviewer's amounts again.
4. A pair is one frame and two lenses. The count is by parts, never by claim.

### Change a hint rule
Change the C# and the Python rule and raise the version. Then run `scripts/ai-service.sh evaluate` and both test suites. Write the bar for success into Git before running an evaluation.

### Add a page
Use `Table`, `Pill`, `Tabs` and the form parts from `frontend/components`, and `confirmFirst` before a final step. Add the page to `navigation.ts` or `site-links.ts`, and to the screen-size and accessibility test. The website must not contain business rules. Do not use the `style` attribute or Next.js's image part: the security policy refuses inline styles.

### Change what a language model receives or writes
Raise the prompt version in `SummaryPrompt.cs`. Run `scripts/assistants.sh show` to read exactly what would be sent. Any live call needs the owner's approval for that one run.

### Add a package
Check the version and licence on the official page, pin it exactly, update the lock file, run the scans and write a decision record. Anything that costs money needs the owner's approval first.

## 8. Run and test
Start commands are in [README.md](README.md), and the first-time setup is in [docs/22-LOCAL-SETUP.md](docs/22-LOCAL-SETUP.md).

| Command | What it covers |
|---|---|
| `scripts/verify.sh` | Locked build, backend tests, website code and built website |
| `scripts/test-browser.sh` | Fictional people of every role in a real browser, five screen widths, accessibility |
| `scripts/test-browser.sh live` | Only the document test, with the real scanner and reader; start both first. Not run on GitHub |
| `scripts/ai-service.sh test` | Reader and training |
| `scripts/test-ai-service.sh` | 16 attempts to break out of the sealed reader |
| `scripts/scan.sh` | 10 security scans |

- **Run suites one at a time.** They share `zubeclaim_test` and disturb each other.
- **The owner's own copy may be running** on ports 3071 and 8071. The browser tests choose free ports. For checks by hand, use other ports, for example 13071 and 18071.
- **Stop only programs you started,** by their process ID, never by port.
- Nothing in the automatic tests reaches the internet's language models or spends money.

**Before every phase report:** two clean builds from fresh copies, all suites, all scans, a scratch database built from nothing and compared, and several protections broken on purpose in a throwaway copy to prove that tests notice.

**Before every commit:** look at the staged files, search for secrets and private details, then commit. The commit check refuses private files, secrets and a personal email address. Push only after the owner says yes to that push.

## 9. History, phase by phase
All work so far took place from 28 December 2026 to 1 January 2027. Each phase, each part of the eye care upgrade and each part of EC-02 has a full report under `evidence/`.

| Phase | Result | Tests passed |
|---|---|---|
| 00 Environment | Ubuntu on WSL 2, tools, verified backups | — |
| 01 Foundation | Closed-by-default API, database, website, scans | 97 |
| 02 Identity | Invitations, two-step sign-in, separate organizations | 151 |
| 03 Coverage | Plans, prices, contracts, coverage checks | 182 |
| 04 Claims | Claim steps, documents, virus scan, decisions, appeals | 225 |
| 05 Payments | Second approval, two officers, ledger, reconciliation | 247 |
| 06 Portals | Member, dashboard, activity and platform pages, browser tests | 281 |
| 07 Document reading and hints | Sealed reader, background worker, learned model | 369 |
| 08 Assistants | Summaries, safe questions, language model with money limits | 470 |
| UX-01 Design | Eye care design for all pages | 489 |
| UX-02 Requests for access | Public form, checked by a person | 513 |
| EC-01a Benefits | Limits, how often, fixed shares | 541 |
| EC-01b Before care | All benefits of a confirmed patient on one page | 555 |
| EC-01c Authorization | Agreement before treatment, benefit set aside | 591 |
| EC-02 S1 Optical limits | Pairs by frames and lenses, larger limits, the eye, safe renewals | 659 |
| EC-02 S2a One visit | Check, requests and claim connected; several authorizations for one claim | 681 |
| EC-02 S2b Parents and guardians | Verified access to one child under 18, conflict rule for staff | 698 |
| EC-02 S3 Insurers outside ZubeClaim | Answers written down by the clinic, checked by a colleague, one list for all work | 729 |
| EC-02 S4a Duties and one list of work | Front desk, insurance desk, billing; take and hand over work | 742 |
| EC-02 S4b Waiting times | Answer clock, treatment before an answer, files on a request, approvals taken back | 757 |
| EC-02 S5 Cost estimates | What the patient would pay, one other choice, "Is this claim complete?" | 775 |
| EC-02 S6a Money for clinics | Unpaid claims by age, money that arrived, reasons, answer times | 798 |
| EC-02 S6b Money with outside insurers | Bills noted by the clinic, what arrived for them, reasons, answer times | 808 |

### Phase 00: environment
- **Why Linux:** the computer's Windows edition was not on the .NET 10 supported list, and the project's first drive was not suitable. The work moved to Ubuntu on WSL 2, with matching checksums (ADR-010).
- The first check was BLOCKED until a supported system, the SDK and tested backups existed.

### Phase 01: foundation
- **Decisions:** one application in four layers instead of many services; everything closed by default; exact package versions; own ports, because another project already used the common ones.
- **Accepted risks:** findings in the PostgreSQL image, and ESLint 9, which its authors no longer support.

### Phase 02: identity
- **Decisions:** no public registration; sessions stored on the server, so sign-out works at once; invitations written to a private folder, because there is no email service.
- **Proof:** with the API's organization check deleted in a copy, the database alone still showed nothing from other organizations.

### Phase 03: coverage
- **Decisions:** three answers, yes, no and unknown; published plans can never change; a clinic must know member number and birth date and sees only the outcome.
- The project was first pushed to GitHub in this period. The owner chose to keep it public.

### Phase 04: claims and documents
- **Decisions:** ClamAV scans every file; a stopped scanner means locked; a different reviewer decides appeals.
- **Accepted risk:** findings without a fix in the ClamAV image.

### Phase 05: simulated payments
- **Decisions:** second reviewer above NGN 250,000; two officers; partly approved claims payable after acceptance or 14 days.
- **Built for trying problems:** amounts ending in .13 are refused once, and amounts ending in .77 are paid but the answer is lost.

### Phase 06: portals
- **Decisions:** members see prepared views, never tables; the platform operator has no emergency access to private data; a member may appeal until a payment is prepared.
- Playwright and axe were added, because only a real browser found the faults listed in section 10.

### Phase 07: document reading and hints
- **Decisions:** the reader runs in a container without internet; hints are called "Worth a closer look"; the learned score is shown only if it passes a bar written down beforehand.
- **The most important lesson of the project:** the first model evaluation looked excellent and was discarded, because the model had learned an accident of the made-up data. It was repeated with new data, a stricter bar and a second world. The model passed, with a smaller lead.

### Phase 08: assistants
- **Decisions:** the owner chose cheap paid models with routing by difficulty instead of free ones, with hard money limits. The model receives only facts written by our code. Off by default.
- **Result of two live tests, 35 claims:** no invented facts were found by reading, but the texts told reviewers nothing new. Recommendation: leave it off for daily use and switch it on for demonstrations.
- **Not finished:** the corrected check and length limit, and the small model for questions, have not been measured live.

### UX-01: eye care design
- **Why:** the owner repositioned the product from general healthcare to eye care insurance, from experience in an eye clinic.
- **Decisions (ADR-031):** only the website changed; no new packages; no form that cannot be answered; planned features carry a label.
- **Proof that nothing broke:** the existing browser journey still runs from coverage check to payment in the new design.

### UX-02: requests for access
- **Decisions (ADR-032):** a request gives no rights; one operator approves with a recorded check; the same answer for everybody; personal details for 30 days; no email and no status page.
- **Found on the way:** an organization whose first invitation had expired was a dead end, and the database alone would have let the operator add an administrator to a working organization. Both are solved.
- **Before the change** the local database was backed up, restored into a scratch database and compared table by table. The backup stays in the private folder.

### EC-01a: eye care benefits
- **Decisions (ADR-033):** benefits group services; the database records and gives back each use; the clinic learns no figures; published plans stay final and can be copied.
- **Changed from the outline:** "needs authorization" waits for EC-01c, so that no plan asks for something clinics cannot do yet.
- **Found on the way:** the hints calculated the insurer's part by rounding the other way round than the decision did, which could differ by one kobo. Both now use the same rule.

### EC-01b: benefits before care
- **Decisions (ADR-034):** a clinic may see price limits and what is left for one confirmed person; never dates or places; the question is recorded before the answer; the patient sees who asked.
- **Found while planning:** checks before care had ignored the yearly limit since Phase 04, so a clinic could read "Covered" with nothing left. Decisions were always right.

### EC-01c: authorization before treatment
- **Decisions (ADR-035):** the existing reviewers answer; an approval sets the benefit aside for 30 days and 14 more; one authorization, one claim; without one the plan allows nothing; urgent care may ask up to 14 days later; after a refusal somebody else decides.
- **How counting stays right:** the database function `active_holds` alone says which holds count. The benefit limits, the yearly limit, the hints and the summaries ask it. Change it only there.
- **Kept simple:** a request and a claim use the same calculation (`LineAllowance`), through the small interface `IPricedLine`.

### EC-02: research and plan
- **Done:** public research on Nigerian HMOs and FHIR, a comparison of 16 scenarios with the code, and a plan in six parts. No code.
- **Learned:** published plans limit glasses inside eye care, per person, often per two years. HMOs must answer within one hour, according to the press. Several use portals, so the phone is no longer the whole problem.
- **Rule for every part:** an outside insurer's answer is never called approved, and never touches decisions, payments or the ledger.

### EC-02 S1: honest optical limits
- **Decisions (ADR-036):** pairs counted by one frame and two lenses over all claims; one larger limit, money only; money for a number of months; a renewal must say what it continues; the eye is a label; same price for every clinic, still unconfirmed.
- **Our own product rules:** a partly paid piece is used, a piece paid by the patient alone is not. Money goes from top to bottom, extras last. An insurer must confirm both.
- **Nothing old changed:** new settings are empty by default, and 150 random cases gave the same answers as the old function.
- **Kept simple:** one level above, no free rules, no prescription values.

### EC-02 S2a: one visit
- **Decisions (ADR-037):** a visit connects and decides nothing; only the clinic sees it; a claim can use several authorizations, each belongs to one claim; when two fit, the clinic chooses; no plan prices in the list.
- **The old link moved:** `claims.authorization_id` became the table `claim_authorizations`. The migration compares both before it removes the column.
- **Order of locks:** first the claim, then the visit.

### EC-02 S2b: parents and guardians
- **Decisions (ADR-038):** only the insurer links; only children under 18; the link belongs to the verified person; it stops by itself on the 18th birthday; a parent can appeal, and the record says so.
- **`my_members` still means only me.** A page about a child sets the child for one transaction, and `viewed_members` checks the link again.
- **Staff stay out of their own child's claims,** also after the link ended (`concerns_me`). A new kind of decision or payment must ask it too.

### EC-02 S3: insurers outside ZubeClaim
- **Decisions (ADR-039):** the clinic's own statement, never "approved"; a colleague checks; facts never change; made-up insurer names; no full name, birth date or 11-digit number.
- **No link at all** between these tables and claims, decisions, payments or authorizations. Do not add one: S6 may compare, but not connect.
- **The database writes the history** (`write_outside_event`), so a step without history is not possible.
- **An insurer on ZubeClaim with a contract cannot be outside** (`is_contracted_name`).

### EC-02 S4a: duties and one list of work
- **Decisions (ADR-040):** three fixed duties; medical reasons and documents only for the insurance desk; today's staff keep everything; new employees start at the front desk.
- **A new page for a clinic needs a duty in three places:** the address (`Policies`), the service (`RequireDuty`) and, for a new table with reasons or documents, a restrictive policy with `clinic_may(2)`. Add the address to `access-rules.txt`; the test then tries it by itself.
- **The numbers 1, 2 and 4 never change.** The program and the database both use them.
- **Taking work never blocks.** Do not turn it into a lock.

### EC-02 S4b: waiting times
- **Decisions (ADR-042):** silence never approves; the clock is worked out from the history and rests while the clinic is asked; each request keeps the hours of its first day; a note about treatment is not an approval; what two approved, two take back.
- **No job marks anything as late.** Do not add one. Ask `answer_clock`.
- **The clinic must not notice a second reviewer.** Every new button or refusal for the clinic must behave the same in `UnderReview` and in `AwaitingSecondApproval`. The test compares whole pages; add new pages to it.
- **A test cannot wait an hour.** `pass-time` in the database tool moves the history of one request into the past. It works only with the test database.
- **Demo:** SYN-WAIT-0001 has a request that is already late.

### EC-02 S5: cost estimates
- **Decisions (ADR-041):** an estimate gives no right; the calculation of claims is used, never a copy; a service without the insurer's yes counts for the patient; at most one other choice, the cheaper one first; the insurer sees no estimates.
- **Nothing that decides or pays may read `quotations`.** A test looks through all database functions. S6 may show an estimate, but not calculate with it.
- **`p_except` can now be a visit.** `active_holds` then leaves out the visit's own approvals.
- **Amounts only with a fresh, recorded question.** `care_facts` has two doors, `quotation_facts` and `claim_facts`. A third one needs the same condition.
- **The check of a claim advises.** `ReadinessRules.Stops` names what the sending step refuses anyway. A new entry there needs the same refusal in `SubmitAsync`.
- **Demo:** SYN-PRICE-0001 in the plan Clear Sight.

### EC-02 S6a: money for clinics
- **Decisions (ADR-043):** only Billing; age from the day a claim was first sent; what arrived is typed by hand, and the agreed amount stands beside an empty field; a note is never changed, only taken back; no write-offs; no ranking of insurers.
- **"Arrived" is not "paid".** Nothing that decides or pays may read `received_payments` or `received_parts`. A test looks through all database functions.
- **All amounts come from `clinic_money`.** A claim stands in one part only. Do not add the three parts together.
- **The clinic must not notice a second reviewer.** `clinic_money` shows such a claim as still under review.
- **S6b must stay apart.** Its tables are named `outside_...`, so that the accepted test for outside records also covers them.
- **Demo:** SYN-MONEY-0001 in the plan Silver has three claims, sent 100, 45 and 20 days before the demo data was written.

### EC-02 S6b: money with outside insurers
- **Nothing is expected without a noted bill (M8).** Then `OutsideBill.Expected` is the smaller of the bill and the amount the insurer named. The age counts from the day of the bill.
- **No link to claims, decisions or payments.** The accepted test for outside records covers the new tables too, and was not changed. Never add native and outside sums together.
- **Undo in order:** first the note about the money, then the bill. The database insists on it.
- **Shared rules** for money that arrived stand in `MoneyNote`, for both kinds of insurers. Change them there only.
- **Billing sees no initials, services or names of people who answered.**
- **Demo:** F-4001 to F-4003 of ZC-Fictional Paper Health. They have no bill, because only real staff can note one.

## 10. Mistakes and fixes
Read the part that matches your task before changing anything there.

### Database and rules
| What went wrong | Cause | Fix and lesson |
|---|---|---|
| A reviewer who had refused a claim could still block the new decision after an appeal | The rule excluded earlier reviewers from deciding, not from confirming | Migration `AppealConfirmation`. Found by describing the rule in plain words and comparing it with the code |
| Error 500 when many people used the same claim | Database commands gave up after 3 seconds while waiting for a lock | Wait 10 seconds, then answer 503 "The system is busy" |
| A claim's history showed a question before the submission | The computer's clock jumped back six seconds | Steps are ordered by claim version. **Never use time for order** |
| Members could have read internal claim steps | An old table rule from before members could sign in | Members get `my_` functions only. Nobody was affected |
| "Used this year" would have revealed a hidden decision | The total included an amount set aside by an unconfirmed decision | Totals leave out what is still hidden. **Numbers can leak secrets** |
| Endless loop in a settlement access rule | The rule read its own table | A `SECURITY DEFINER` function does the lookup |
| Upgraded members got an impossible birth date | The migration used a default value | Migration corrected; the database refuses such dates |
| A database function confused a parameter with a column | Both had the same name | All parameters were renamed |

| The tool that writes migrations wanted to rename the authorization column of claims to the visit column | One column disappeared and another of the same type appeared, so it guessed | Replaced by a copy that compares both sides. Found by reading it before running it. **Always read generated migrations** |

### Coverage
| What went wrong | Cause | Fix and lesson |
|---|---|---|
| A claim could use only one authorization, although a doctor may order more during the visit | EC-01c was designed around one request per claim, and no test followed a whole visit | Solved in S2a: a claim can use several. **Walk through a real working day before fixing a data model** |
| "Covered" although the yearly limit was used up | The limit arrived in Phase 04, and nobody went back to the check from Phase 03 | The check includes it. **When a new limit is added, look at every place that promises something** |

| My first design counted one claim as one use of "a pair of glasses" | I looked at one ordinary claim and not at a person's year. Five pairs on one claim would have been one use, and one pair in two visits two | The owner noticed it in the plan. Now parts are counted over all claims. **Test a counting rule with odd bundles before writing it down** |
| The demo's insured member was invited for the wrong patient on a new installation | The setup took the first enrolled number in alphabetical order, and `SYN-EYE` comes before `SYN-MEM`. Since EC-01c | It now looks only at the numbers `SYN-MEM-`. Found by running the setup against a copy of the database |

### API and build
| What went wrong | Cause | Fix and lesson |
|---|---|---|
| Wrong settings printed a long error with internal details | Settings were checked too late | They are checked before the server starts, and only their names are shown |
| Started from another folder, the API used wrong ports | .NET looked for the settings file in the current folder | It always loads the file beside the program |
| "SDK not found" in one terminal | Another .NET installation came first | `global.json` names both places. The version is pinned to 10.0.116 |
| A new page was missing from Git | An ignore rule for `coverage/` folders matched the coverage page | The rule now names exact folders. Only a clean build noticed |
| npm audit failed now and then | The internet connection dropped | Run it again. A scan that cannot run counts as failed, never as passed |
| Image download failed | Docker's Windows sign-in helper did not work in Ubuntu | The scan script uses an empty, temporary Docker configuration |

### Website
| What went wrong | Cause | Fix and lesson |
|---|---|---|
| Screen readers heard "Remove" instead of "Remove report.pdf" | Our class name `hidden` already meant something in Tailwind | Use `sr-only`. **Do not reuse Tailwind names** |
| Pages were too wide on phones | Our class name `table` clashed too | Use the `Table` component, which scrolls in its own box |
| A warning about page differences in development | The ColorZilla browser extension changed the page | The body ignores attributes added by extensions |
| A browser test failed in the clean build | Styles were committed without repeating the browser tests | Run the browser tests after every visual change |
| A long name without spaces made the operator's page up to 864 pixels too wide | A heading beside a label does not break long words by itself | `overflow-wrap:anywhere`. Found because one clean build failed by a single pixel; **a test that fails now and then is a finding** |
| A page could show an answered request as still waiting | Two refreshes overlapped, and the older answer arrived last. In shared code since Phase 02 | `newestOnly` in `frontend/lib`: only the newest answer counts. Use it for everything that is loaded again |
| Labels saying "Planned" were stretched across the page | My class name `planned` was used for a list and for the label | One name for one thing. Only looking at pictures showed it; all tests had passed |
| `outline` for a button style | Also a reserved Tailwind word | Renamed to `bordered` |
| The new sign-out button would have looked successful even when it failed | It always went to the sign-in page | It says "You are still signed in" when the request fails |
| The first home page text said AI helps to "read faster and miss less" | Nobody ever measured that | Reworded. Claims on the website need evidence, too |

| The reviewer's page repeated the same long sentence beside every service | The text about what is left grew with S1, and it stood once per service | It stands once per page. Only looking at pictures showed it; all tests had passed |

| The visit page advised "send the claim" while a second approval was still being decided | The advice looked first at whether there was a claim | It now says to wait. Found by the browser journey, which followed a whole visit |

### Tests and tools
| What went wrong | Cause | Fix and lesson |
|---|---|---|
| **The assistant's test talked to the owner's running copy, and its clean-up stopped it** | Same ports, and programs were stopped by port | Use own ports, and stop only your own process IDs |
| Tests failed when two suites ran together | They share one test database | Run one suite at a time |
| The API did not start within 20 seconds in a clean build | The computer was overloaded | The limit is 60 seconds. Do not run heavy work side by side |
| A scanner reported fake values in tests as secrets | They looked real | Rewrite the value; do not add an exception |
| Semgrep reported a harmless name in Python | It looked like a common mistake | The code reads the file's trailer instead. No exception was added |
| Four phase reports named one security scan too many | The .NET check prints a second PASS line, and lines were counted | Numbers corrected; no scan was missing. Count results by name |
| Instructions could have removed other projects' certificates | They named `localhost` | Remove only by the certificate's fingerprint |
| The live document test broke unnoticed, and the report first said it had passed | It runs only locally, and the report was written in the same step as the test | Run `scripts/test-browser.sh live` after changing an address it uses. **Write a result down only after reading it** |
| One of twelve deliberate faults was not caught: a coating paid while its lens is refused | The rule was right, but the test had only a claim without any lens | The case is now tested. **This is what deliberate faults are for: they test the tests** |
| Two deliberate faults seemed to be caught, but by the wrong test | The broken code did not compile, so the tests ran on the build before | Check that a deliberate fault compiles, and that the **right** test fails. Run an unbroken version for comparison |
| A test with twelve requests at once got strange refusals | All twelve shared one browser's cookies, so their anti-forgery tokens did not match | Each simulated visitor gets its own browser |
| Two copies of the same database structure looked different | PostgreSQL writes the same rule in other words after a restore | Dump and restore both copies before comparing |
| Two tests failed after a message and a coverage answer got new fields | They list every field that leaves the API. That is their purpose | Look at each new field, decide whether that reader may see it, then add it to the list. Never loosen the list |
| The authorization journey failed in one of two clean builds, at two minutes past midnight | The browser test took its date from UTC, the system counts days in Lagos. For one hour each night the test asked for a treatment "yesterday", and the system rightly wanted a reason | The test uses the day in Lagos. **A test that depends on the time of day must use the same calendar as the rule** |
| The new demo plan was missing after the update, without any message | Its member number was already taken in the demo data, and the setup skipped it silently | The example has its own number, and the setup says when it leaves something out. Found by looking at the database after the update |
| The whole backend suite gave no result at all | My own ten-minute limit ended it, and the output was kept back until the end | Write the output to a file while it runs. **A run that did not finish is no result, not a good one** |
| A test about the activity record failed although nothing was wrong with it | It compared the order of two entries, and the clock had jumped back ten seconds between them. The database shows 20 such jumps | The test compares the content. The order is an open item |
| A summary test failed in one of two clean builds: the job never started | The computer's clock jumped back 20 seconds, so "not before 18:59:22" was still in the future | A new job is ready at once; the time to wait is used only after a failure. A test now recreates the jump. Since S2a the list for reading documents does the same |
| The test of the 100 open requests failed once in a clean build: 2 accepted instead of 5 | Most likely the computer was overloaded: "full" and "too busy" give the same answer, and the test counted both as full. Not proved | The test now checks what matters: every accepted request was kept, never more than 100, and an honest answer to everybody else |
| Some tests set a time only one second into the past | This computer's clock jumps back 10 to 20 seconds every few minutes | They use an hour, and test helpers no longer look for "the newest" by time. **Leave a wide margin whenever a test touches time** |
| The browser tests failed on GitHub for S2a (commit `400227a`), but never here | After "Yes, authorize" the test reloaded the patient's page at once. The payment request was still on its way, and that page does not refresh itself. A slower computer lost the race. Making every sent request 1.5 seconds slower repeated the same failure at the same line, and showed a second such place at "Accept" | Every confirmed step in the browser tests now waits for the server's answer. The program was right. The failure for S1 (commit `196782e`) probably had the same cause, but its details were never visible. **To find a race, slow the requests down on purpose; do not add retries** |
| Every request to link a family failed with an error at first | The activity record accepts details only for a fixed list of settings, and I had added "Parent, BirthCertificate" | The rule stayed, and the detail was dropped; the link itself keeps the proof. **When an old protection stands in the way, first ask why it is there** |
| One of fourteen deliberate faults was not caught: the parent's and the child's records mixed on one page | The rule was right, but the parent in the test had no cover, so there was nothing to mix | The parent in the test now has cover and a check. **To test that two things stay apart, both must exist** |
| A rehearsal of a database update showed "no differences", although the update had failed | It failed on the copy and on the empty database in the same way, so both were equal | The rehearsal now checks that the last step exists. **Equal is not the same as finished** |
| The form for inviting staff started with the most powerful role | A list without a choice shows its first entry | It starts empty. **Never let a form choose a person, a role or a right by itself.** The same mistake was in the family form (S2b) |
| Tests failed now and then with "service unavailable" | I first blamed the busy computer. The database log showed the real reason: the list of access requests cleaned up all 22,000 names again for each request and took over 10 seconds | The work is done once for the whole list: 0.6 instead of 30.6 seconds. **"The computer was busy" is a guess until the log says so** |
| After that, a different test still failed in each clean build | The Windows clock was 14 seconds slow and its time service was stopped. Ubuntu corrected the time from the internet, Windows set it back, four times a minute. The database driver very probably measures its 3-second limit with this clock | The owner synchronized the Windows clock. Two clean builds then passed without a single jump. **If random tests fail, first watch the clock for a minute.** This also explains the clock jumps noted since S1 |
| A test was called "the same as in the database" but never asked the database | I had compared our rule only with my own expectation | It now compares all combinations with the database. **A test name is a promise too** |
| The first clean build of S5 failed in an older browser test | I ran only my new journey first, but it sends one more claim | **After adding a journey, run all of them before the long proof** |
| One of fourteen deliberate faults was not caught: claims could add up to more than the money that arrived | The example in the test also had a reference of one letter, which is refused for its length. The test passed without the rule it was written for | Each refused example now checks the reason, and the database rule has its own test. **A refusal proves nothing until you know why it was refused** |
| On a phone, amounts on the page Money stood outside the screen, twice on the same page | Automatic checks accept a table that scrolls. I corrected the first table and did not look at the second | Both are lists now. **After fixing a fault, look for its twin on the same page** |
| The setup could not write a demo bill for an outside insurer | The database accepts a note only from the signed-in staff member, and the setup is nobody | The rule stayed, and the owner notes the bill in the guide. **Do not open a rule for the sake of an example** |
| The code scan failed only after two long builds | The scans ran last | **Run the scans before the long proof** |
| Between midnight and 01:00 pretend bills had the date of the day before | Containers count in UTC | The tool uses the day in Lagos. **"Today" always needs a place** |
| One of sixteen deliberate faults was not caught: the insurer's time could run backwards | The test allowed 44 to 61 minutes. Right was 50, and the wrong answer was 60 | The range is 44 to 56. **A generous range in a test must still exclude the wrong answer** |
| A browser test failed in the second clean build of S4b, after 13,000 seconds | The computer had gone to sleep for three hours. Sign-in ends after 30 idle minutes, so the next click was refused | The suite was repeated completely. **Look at the clock record before looking at the code,** and keep the computer awake during a proof |
| Another fault seemed to be caught, but the unbroken version failed as well | I had just extended the test, and its own count was wrong | Repeated after the correction. **First run the good version, then the broken one** |
| The browser tests failed on GitHub for S4a (commit `b7648db`): a page was 2 pixels too wide on the narrowest phone | A button names an authorization code. Codes are random, and this one had many wide letters. The page had been so since S2a and passed by luck | Long buttons wrap onto a second line. The check now replaces every code with the widest one. **If data is random, test with the worst case, not with today's** |

| The hint "Looks like the same bill twice" could miss a duplicate | It compared only with claims that were **created** earlier. An old draft sent after a newer claim was not compared, and a clock that jumped back had the same effect. Since Phase 07 | Claims that were already looked at count too. Found because one clean build failed when the clock jumped. **A test that fails now and then can be right** |
| Deliberate faults in the database seemed to be caught by the wrong test | The program still contained the last deliberate fault of the round before | The script builds the good version again after each round |

### Documents and learned model
| What went wrong | Cause | Fix and lesson |
|---|---|---|
| The first model won too easily | A third of the honest claims were physiotherapy courses, so it learned "repeated visits are honest" | Result discarded, data and bar changed, second world added. **Distrust surprisingly good results** |
| Scans were read badly: 28% right, 16% wrong | Noise, and doubtful words were accepted | Noise filter and a minimum confidence: 95% right, 0% wrong. Doubtful means "unclear" |
| The reader could not open its key file | The container ran as another user | It runs with the caller's user ID |
| A comment claimed a test used an unknown layout | It was not true | Corrected. Comments and reports are checked like code |

### Assistants
| What went wrong | Cause | Fix and lesson |
|---|---|---|
| A crash after a paid answer would have paid twice | The text was saved only at the end | The text is saved together with the finished step |
| "How many claims got turned away?" was answered with all claims | Our own reader guessed from part of the question | It answers only when it understands every important word |
| The check rejected two correct texts | It was too strict about some wording | Corrected; both texts are now tests |
| Four answers were cut off | Our own length limit was too low | Limit raised, not yet measured live |
| An answer without choices crashed the gateway | The code expected at least one | Treated as a failed call |
| Summaries were long and put problems last | The instructions did not ask for it | Prompt version `summary-2`; the built-in summary changed too |
| "The insurer would pay NGN 0.00" was misleading | It did not say that an unlisted service was not counted | The fact now says so |
| A command that could spend money ran without a separate question | It was part of a longer command, and was stopped in time | `on` and `measure-live` ask for a typed "yes" |

## 11. Open items
| Item | Reference | When |
|---|---|---|
| A member who loses every way to sign in cannot be reset | TR-21, ADR-024 | Before real people use it |
| A mistyped email could invite the wrong person | TR-37 | Before real people use it |
| The second-approval amount can be changed by one person | TR-35 | Owner decides |
| Passwords are not compared with lists of leaked ones | TR-02 | Before publishing |
| We cannot verify that AI companies keep nothing | TR-57 | Legal review before real data |
| Corrected summaries and the question model not measured live | Phase 08 report | Needs the owner's approval to spend |
| Response times | NFR-04 | Phase 10 |
| The local database has no automatic backup. Before each change since UX-02 it was backed up by hand and restored as a test, but nobody has practised a real recovery | TR-15 | Phase 10 |
| An unused approval can block a benefit for up to 104 days, and an insurer with one reviewer can get stuck | TR-77, TR-78 | Owner accepted; review with a real insurer |
| Validity, late requests and rules for urgent care are our own choice | ADR-035 | An insurer and a lawyer, before real data |
| The benefit pages and the clinic's reasons need a legal review | TR-80, ADR-034 | Before real data |
| The activity page sorts by time. If a computer's clock jumps back, two entries can stand in the wrong order; the entries themselves are right. A running number in the table would solve it | S2a | Phase 10, or earlier if the owner wants |
| One claim-check test (`Work_is_done_once_survives_a_crash_and_stops_after_five_failures`) failed once in a deliberate-fault run and not in eight repeats. Likely cause, not proven: "try again" starts from the current time, and the clock jumped back. The check would only wait some seconds longer | S2a | With the next database change to the check queue |
| Findings in the container images; exceptions expire 31 March 2027 | TR-16 | Check every phase |
| ESLint 9 is no longer supported | TR-17 | When Next.js's plugins accept version 10 |
| Notices on a locked phone, a membership card with a code, and limits for each device | [Phase 09 plan](evidence/phase-09/10-mobile-exclusive-features.md) | Owner decides at M15 or before public use |
| MAUI 11 is supported until 9 May 2028, so the app needs a yearly upgrade | N1 | Before that day |
| Ubuntu 22.04 standard support ends in 2027 | ADR-010 | Plan a move |

**Limits of today's functions,** found for EC-02 and listed as L1 to L15 in [evidence/ec-02/02-existing-capabilities.md](evidence/ec-02/02-existing-capabilities.md). The most important:
- Solved by S2a: L1 (one authorization for a claim), L7 (typing services again) and L8 (nothing connects a visit).
- Solved by S1: L2 (limits inside limits), L3 (money that starts again), L4 (pieces) and L5 (the eye).
- **Open after S1:** use under another plan or an unnamed code is not found when a plan is renewed; an administrator can start a limit again on purpose, which is recorded; frame and lenses become free again on their own dates; nobody knows whether glasses were handed over.
- Solved by S4a to S6b: duties for clinic staff, waiting times, cost estimates and unpaid money. What stays open is in the reports of these parts.
- Solved by S3: L14 (every insurer had to use ZubeClaim). A clinic can write down answers of others; nothing is sent to them.
- **Assumption (owner, D3):** an insurer pays every clinic the same price for the same service. Unconfirmed. If it proves wrong, add an optional price list to the contract between insurer and clinic, used before the plan's price. Published plans and past claims stay as they are.

The complete list of 123 threats, none of them only planned, is in [docs/21-THREAT-REGISTER.md](docs/21-THREAT-REGISTER.md).

**The owner's notes for later parts (nothing built):**
- Open after S6a and S6b: nobody checks a note about money a second time, and a clinic cannot say that it accepts a missing amount. An outside answer can have one bill only.
- S6 was the last S part (owner, 31 December 2026). All S parts are complete.

## 12. Before Phase 09
The questions that stood here are answered in the accepted plan, [evidence/phase-09](evidence/phase-09/README.md). In short:
- **Scope (owner, 1 January 2027):** every function of the website for all roles, with .NET MAUI, Android first.
- **Sign-in:** OpenIddict in our API, Authorization Code with PKCE. Passwords are typed only in the phone's browser.
- **Connection:** USB cable with `adb reverse`. Nothing is opened to a network.
- **Eight stages** (owner, 1 January 2027), each with four approvals. Inside a stage, work continues without asking.
- **Two proofs come first, in part M00 of stage 1:** building in Ubuntu, and a local certificate that the phone's browser accepts. At least 40 GB must be free.
- **A new function on the website** also needs a line in the [parity matrix](evidence/phase-09/02-mobile-feature-parity-matrix.md).

## 13. Keeping this file true
At the end of each phase, and after any fault worth remembering:
1. Update sections 2, 9 and 11, and the date at the top.
2. Add mistakes to section 10: what went wrong, why, and the lesson. Include the assistant's own mistakes.
3. Correct sections 4 to 8 if the code changed. The code is right when the two differ.
4. Update START-HERE.md if a button, command or menu changed, and README.md, PHASE-STATUS.md, the threat register and the decision records where needed.
5. Never add secrets, private addresses, computer details or real people's data.
