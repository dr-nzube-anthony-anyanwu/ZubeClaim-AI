# Architecture decision records
| ADR | Status | Decision | Rationale / trade-off |
|---|---|---|---|
| 001 | Approved by owner, 28 December 2026 | .NET 10 modular monolith | Enterprise C# learning; avoid service sprawl |
| 002 | Approved by owner, 28 December 2026 | PostgreSQL + optional pgvector | One durable store, lowers cost; scope queries carefully |
| 003 | Approved by owner, 28 December 2026 | Next.js single multi-role web | Familiar stack; requires strict backend resource policies |
| 004 | Approved by owner, 29 December 2026 | Explicit AI workflow with provider adapter | Observable bounded agents; validate SDK/model support at phase 08 |
| 005 | Approved by owner, 29 December 2026 | Python for OCR/ML only | Use familiar ML ecosystem; internal service adds operational overhead |
| 006 | Approved by owner, 28 December 2026 | Synthetic data, simulated settlements | Privacy and financial safety; cannot establish real-world effectiveness |
| 007 | Approved by owner with the Phase 09 plan, 1 January 2027 | Android MAUI first, for all roles | C# learning and physical Android testing. Details follow as ADR-044 to ADR-052, each with its step; drafts are in `evidence/phase-09/13-architecture-decision-drafts.md` |
| 008 | Approved by owner, 28 December 2026 | Local-first, no K8s | Limited development hardware and prior deployment friction |
| 009 | Approved by owner, 28 December 2026 | Same-origin web cookie and antiforgery | Avoid browser token persistence; mobile OIDC provider selected later |
| 010 | Approved by owner, 28 December 2026 | Develop in Ubuntu 22.04 on WSL 2, repository in the Linux file system | .NET 10 supported there; uses local disk space. Details below |
| 011 | Approved by owner, 28 December 2026 | Default deny before sign-in exists | Proves anonymous refusal in Phase 01; Phase 02 replaces the reject-all scheme |
| 012 | Approved by owner, 28 December 2026 | Dependency policy: exact pins, lock files, enforced audits | Safer updates; needs regular review |
| 013 | Approved by owner, 28 December 2026 | Restricted local database login; secrets outside the project | Least privilege from the start; roles expand in Phase 02 |
| 014 | Decided by owner, 28 December 2026 | Dedicated local ports | Avoids conflicts with the owner's other projects |
| 015 | Follows the plan approved 28 December 2026 | One HTTPS front door that forwards /api | Same-origin cookies; small custom server to maintain |
| 016 | Follows the plan approved 28 December 2026 | Organization separation in the API and the database | Two independent layers; every query needs an identity |
| 017 | Follows the plan approved 28 December 2026 | Server-side sessions and encrypted sign-in keys | Instant sign-out and role changes; one more database read per request |
| 018 | Follows the plan approved 28 December 2026 | Coverage rules: fixed versions, exact money, answers of yes, no or unknown | Explainable and repeatable; corrections need a new version |
| 019 | Follows the plan approved 28 December 2026 | Eligibility through one narrow database function; guarded sign-in reset | Clinics cannot browse members; some people cannot be reset by their administrator |
| 020 | Follows the plan approved 28 December 2026 | Claims: fixed steps, fixed versions, limits kept by the database | Safe with many people at once; every rule exists twice |
| 021 | Follows the plan approved 28 December 2026 | Documents: recognized by content, scanned, encrypted, download only | Uploads wait while the scanner is off |
| 022 | Follows the plan approved 29 December 2026 | Second approval for large amounts | Slower for large claims; no single reviewer can approve them |
| 023 | Follows the plan approved 29 December 2026 | Simulated payments, double-entry ledger, reconciliation | Every payment needs two officers; mistakes are reversed, never edited |
| 024 | Follows the plan approved 29 December 2026 | Members see prepared views only, and may appeal until payment starts | Safe by design; every new detail for members needs a database change |
| 025 | Follows the plan approved 29 December 2026 | Platform operator sees totals only; activity record; suspension | No emergency access, so some support questions need the organization itself |
| 026 | Follows the plan approved 29 December 2026 | Real-browser tests with Playwright and axe | Slower than other tests; finds what they cannot |
| 027 | Follows the plan approved 29 December 2026 | Hints: clear rules, weak learned score, a person answers strong hints | More work for reviewers on marked claims; no automatic decision |
| 028 | Follows the plan approved 29 December 2026 | Sealed reading service, background worker without table rights | One more program to start; documents wait while it is off |
| 029 | Follows the plan approved 29 December 2026 | Assistants in a fixed order on Microsoft Agent Framework; only the writer may use a language model | Eighteen more packages, some already part of .NET; summaries say less than a free model could |
| 030 | Follows the plan approved 29 December 2026, changed by the owner the same day | OpenRouter with cheap paid models chosen by difficulty, off by default, money limits in the database | Small costs once switched on; a second approval is needed for that |
| 031 | Follows the plan approved 29 December 2026 | Eye care positioning and one design system, without new packages | Every page changed at once; business rules, API and database did not |
| 032 | Follows the plan approved 29 December 2026 | Visitors may request access; only a person approves | First place where strangers can store data; the software cannot prove who they are |
| 033 | Follows the plan approved 29 December 2026 | Eye care benefits: limits, how often, fixed shares; the database records each use | More rules to explain; past claims are not counted |
| 034 | Follows the plan approved 29 December 2026 | Benefits before care: a clinic sees all benefits of one confirmed person | Clinics learn more than before, including price limits; every look is recorded and visible to the patient |
| 035 | Follows the plan approved 29 December 2026 | Authorization before treatment, decided by people, with the benefit set aside | Clinics need not phone; a hold can block a benefit for some weeks. Without a fitting authorization such a service is not paid |
| 036 | Follows the plan approved 30 December 2026 | Honest optical limits: pairs counted by frames and lenses, larger limits, money per number of months, the eye as a label | Closer to published plans, and old plans calculate the same; some choices are ours and need an insurer's confirmation |
| 037 | Follows the plan approved 30 December 2026 | One visit connects check, requests and claim; a claim can use several authorizations | Less typing and fewer split bills; one more record to look after, seen by the clinic only |
## ADR-010: WSL development environment and repository location
- **Date and status:** 28 December 2026. Approved.
- **Context:** The Windows edition in use is not on the .NET 10 supported list, and the original project drive was not suitable for an active repository.
- **Decision:** Build, test and run ZubeClaim AI in Ubuntu 22.04 on WSL 2. Keep the working repository at `~/projects/ZubeClaim-AI`. Use VS Code through its WSL extension and run Claude Code inside Ubuntu.
- **Alternatives:** .NET directly on Windows (simpler, unsupported); repository on a mounted Windows drive (slower file access); a dev container (possible later, uses more disk); new hardware (cost).
- **Security and privacy:** Linux file permissions apply. Windows programs can still read WSL files, so this is not a security boundary. ZubeClaim must not use any AWS or Azure credentials on the development computer. Bind services to loopback; synthetic data only.
- **Cost and licensing:** No charge for the tools. Docker Desktop is free only within its size and revenue limits; owner to confirm.
- **Migration:** Back up first, copy rather than move, compare checksums, keep the original until the owner accepts the copy.
- **Rollback:** Return to the original folder or the backup. Removing the Ubuntu distribution deletes everything in it, so never do that without a verified backup.
- **Tests:** `dotnet --info`, `node --version`, `git --version` and `docker version` pass in Ubuntu; VS Code and Claude Code open the repository there; file checksums match.
- **Risks:** Ubuntu and Docker share disk and memory. Phase 09 Android tooling needs a separate check. Ubuntu 22.04 standard support ends in 2027, so plan a move to a newer LTS.
- **Owner approval:** Approved by Dr. Anthony Anyanwu, 28 December 2026.
# Approved decision details
Approved by Dr. Anthony Anyanwu, 28 December 2026.

## ADR-001: .NET 10 modular monolith
- **Context:** One developer, modest hardware, and a goal of learning enterprise C#.
- **Decision:** One deployable ASP.NET Core application with four projects: Domain, Application, Infrastructure and Api. Dependencies point inward: Domain depends on nothing; Application on Domain; Infrastructure on Application and Domain; Api on Application and Infrastructure. Features are folders inside these projects.
- **Alternatives:** Microservices (more deployment, network and security work for no current benefit); one single project (nothing would enforce the boundaries).
- **Security:** One place to enforce authorization. An automated test fails the build if a project breaks the dependency rules.
- **Cost and licensing:** Free; .NET is MIT licensed. .NET 10 is supported until 14 November 2028.
- **Rollback:** Clear boundaries allow a module to be split out later.

## ADR-002: PostgreSQL as the only data store, pgvector later
- **Context:** Claims need transactions, constraints and row-level security.
- **Decision:** PostgreSQL 17, using the official Debian "bookworm" image pinned by digest. pgvector is not installed now. If Phase 08 needs it, a separate ADR will cover changing to a pgvector image.
- **Alternatives:** The Alpine image (smaller, but later moving to the Debian-based pgvector image can change text sorting and require index rebuilds); SQL Server (licensing); separate queue and vector services (more to run).
- **Security:** The application's database role never owns tables, is not a superuser and cannot bypass row-level security. Migrations use another role.
- **Cost and licensing:** Free; PostgreSQL licence.
- **Rollback:** Dump and restore. Major version changes need a tested restore.

## ADR-003: One Next.js web application for all roles
- **Context:** Providers, insurers, members and operators need different screens but share components.
- **Decision:** One Next.js and TypeScript application. It holds no business rules and makes no authorization decisions.
- **Alternatives:** One application per role (duplicated work); Blazor (all C#, but not the blueprint choice).
- **Security:** Hiding a screen is not access control; the API checks every request. Only settings that are safe to publish may use the `NEXT_PUBLIC_` prefix, and a test checks the built files.
- **Cost and licensing:** Free; MIT.
- **Rollback:** The API does not depend on the frontend, so it can be replaced.

## ADR-006: Synthetic data and simulated settlements only
- **Decision:** All records are generated and fictional. No real patients, members, providers, tariffs or identifiers. No payment provider is connected; settlement references are simulated.
- **Alternatives:** Anonymized real data (re-identification and legal risk); a payment sandbox (unnecessary exposure).
- **Security and privacy:** Removes the most serious privacy harm, but does not replace security controls.
- **Limits:** Results cannot show real-world accuracy, savings or regulatory compliance.
- **Rollback:** Any use of real data needs a new ADR plus legal, privacy and security review.

## ADR-008: Local-first, no Kubernetes
- **Context:** Limited development memory, shared by Ubuntu and Docker.
- **Decision:** Run the API and frontend directly in Ubuntu and only PostgreSQL in Docker Compose. Everything listens on the loopback address. No Kubernetes, message broker or always-on monitoring.
- **Alternatives:** Everything in containers (slower to build and debug here); Kubernetes (unneeded).
- **Security:** Nothing is reachable from the network. Compose uses its own project name, network and volume so other projects are untouched.
- **Cost and licensing:** Free. The owner confirmed on 28 December 2026 that they qualify for Docker Desktop's free use.
- **Rollback:** Containers for the API and frontend can be added later.

## ADR-009: Same-origin web session cookie with antiforgery
- **Context:** Tokens stored in a browser can be stolen by injected scripts.
- **Decision:** From Phase 02, ASP.NET Core Identity issues a Secure, HttpOnly, SameSite cookie. Changes also need an antiforgery token. The browser talks only to the web origin, which forwards `/api` to the API. No cross-origin (CORS) access is enabled.
- **Clarification:** Ports 3071 and 8071 are different origins, so forwarding through the web origin is what makes this same-origin during development.
- **Alternatives:** Tokens in browser storage (theft risk); a custom JWT issuer (easy to get wrong; prohibited by the security architecture).
- **Phase 01 effect:** Only the default-deny rule is built. No sign-in, cookie or forwarding of user requests exists yet.
- **Mobile:** Remains undecided until Phase 09 (ADR-007).
- **Rollback:** Sign-in can change without changing business modules, because they rely only on authorization policies.

## ADR-011: Default deny before sign-in exists
- **Context:** Phase 01 must prove that anonymous access is refused, but user accounts arrive in Phase 02.
- **Decision:** A fallback authorization policy requires a signed-in user on every endpoint that does not say otherwise. Phase 01 registers a "reject all" authentication scheme that never signs anyone in and answers 401. Only `/health/live` and `/health/ready` are public, and a test holds that exact list.
- **Test users:** A fake authentication scheme exists only in the test project, to prove that 200 and 403 work. It is not compiled into the API.
- **Alternatives:** Mark each endpoint as protected (one forgotten attribute exposes data); start Identity early (outside this phase).
- **Consequence:** Unknown addresses may also answer 401 instead of 404. This reveals less, and will be tested.
- **Rollback:** Phase 02 replaces the reject-all scheme with Identity. The fallback policy stays.

## ADR-012: Dependency policy
- **Decision:** Exact versions, lock files, one NuGet source, and as few packages as possible. .NET packages stay on the 10.x line. Prefer built-in .NET features.
- **Compatibility pins:** TypeScript 6.0.3, not 7.x, and ESLint 9.39.5, not 10.x, because the plugins used by Next.js's lint package do not accept the newer versions.
- **Install scripts:** npm install scripts are off by default and allowed one by one after review.
- **Scanners:** Trivy and Semgrep are pinned and checked by SHA-256. Trivy had a supply-chain compromise in March 2026 (GHSA-69fq-xp46-6x23). The Trivy GitHub Action will not be used; CI will download a pinned, checked binary.
- **Licences:** Permissive licences preferred. Anything else is listed and reviewed.
- **Rollback:** Every version change is its own commit.

## ADR-013: Local database access and secrets
- **Decision:** The PostgreSQL administrator account is used only for setup. The API uses `zubeclaim_app`, which can connect but is not a superuser and cannot create tables, roles or databases, or bypass row security.
- **Phase 02:** Adds the schema owner and migration role, table permissions and row-level security, as the roadmap requires. Phase 01 has no tables.
- **Secrets:** Random passwords are generated on this laptop into `~/.config/zubeclaim-ai`, outside the project, with owner-only access and without being displayed. The API reads its password from .NET user-secrets. These are not encrypted on disk, so they are for local synthetic data only.
- **Tests:** A separate `zubeclaim_test` database in the same container. Tests never touch the development database.
- **Alternatives:** The administrator account for everything (one flaw would expose everything); passwords in the Compose file (would reach Git).
- **Rollback:** The container and volume belong only to ZubeClaim. Deleting them still needs owner approval.

## ADR-014: Dedicated local ports
- **Decision:** ZubeClaim AI uses its own ports on 127.0.0.1: web **3071**, API **8071**, Python AI/ML service **8072** (reserved for Phase 07) and PostgreSQL **5433**. Phase 04 added the virus scanner on **8073**, checked in the same way.
- **Context:** Port 8080 is used by another of the owner's projects. The four ports were checked in Ubuntu and Windows, including Windows' reserved ranges.
- **How it stays correct:** `config/local-ports.env` is the reference. The database script reads it. .NET, Next.js and VS Code settings hold the number in their own files, and `PortAssignmentTests` fails if one differs or an old port returns.
- **Security:** No change: loopback only, and the browser will use only the web origin (ADR-009).
- **Alternatives:** Common defaults such as 3000 and 8080 (conflicts); random ports (hard to document and secure).
- **Rollback:** Change the file and the settings the test names.

## ADR-015: One HTTPS front door
- **Decision:** `frontend/server.mjs` serves the website over HTTPS on 3071 and forwards `/api` to the API on loopback. It replaces the caller's forwarding headers with true values and refuses unknown host names.
- **Why not Next.js rewrites:** several past Next.js advisories concerned request forwarding, and rewrites are fixed when the site is built.
- **Certificate:** valid for `localhost` only and unable to sign others. The owner trusts it in Windows once. Its private key stays outside the repository.
- **HSTS is not sent locally.** Browsers apply it to every port on `localhost`, so it would break the owner's other projects. It is required on a real domain.
- **Rollback:** a standard reverse proxy can replace this file in deployment.

## ADR-016: Two layers of organization separation
- **Decision:** The API checks organization, role and two-step sign-in. PostgreSQL row-level security checks again. The API tells the database who is asking, for one transaction only; the database confirms the membership itself.
- **Accounts:** `zubeclaim_migrator` owns the tables and changes them. `zubeclaim_app` runs the API, owns nothing, and cannot delete staff, audit entries or users.
- **Rules in the database:** membership only through a valid invitation; nobody changes their own role; audit entries can only be added; the platform operator sees organization names but no staff lists or insured members.
- **Hidden records:** another organization's record answers 404, the same as a missing one.
- **Limit:** user accounts are not owned by one organization, so the `identity` tables have no row rules. A serious API flaw could expose names and emails (TR-18).
- **Alternatives:** filters in the API only (one mistake exposes data); a database per organization (too heavy here).
- **Rollback:** forward only, through a new migration.

## ADR-017: Server-side sessions and sign-in keys
- **Decision:** The cookie holds two IDs. The session is a database row, checked on every request, so sign-out, suspension and role changes work immediately. Limits: 30 minutes idle, 8 hours in total.
- **Keys:** the keys that protect cookies are stored in the database, encrypted with a certificate kept outside it. Authenticator secrets and recovery codes are encrypted with those keys.
- **Passwords:** at least 14 characters, no forced symbols, PBKDF2 with 210,000 rounds, lockout for 15 minutes after 5 failures.
- **No public registration,** so the ready-made Identity endpoints are not used; the same Identity library is.
- **If the certificate is lost:** everyone is signed out and must set up two-step sign-in again.

## ADR-018: Coverage rules
- **Decision:** The rules are plain C# in `CoverageEvaluator`, with no database, clock or randomness. The same facts always give the same answer, and each answer stores the rule version.
- **Three answers:** covered, not covered, unknown. Missing information is always unknown, never a guess.
- **Published is final.** A published plan version cannot be changed by anyone, including the account that owns the tables. Overlapping dates for versions, contracts and enrollments are refused by the database, even when two people save at once.
- **Money:** `decimal` in C#, `numeric(19,2)` in the database, text in JSON. Only the member's share is rounded; the insurer pays the remainder, so the parts always equal the price.
- **Dates:** whole days, first and last included, using the calendar date in Nigeria. A renewal without a gap does not restart a waiting period.
- **Not yet:** the yearly limit is stored but not checked, because there are no claims to count until Phase 04.
- **Rollback:** publish a corrected version; past answers keep their rule version.

## ADR-019: Narrow access for clinics, and sign-in reset
- **Decision:** A clinic cannot read members, enrollments, plans or prices. One database function answers for one person, named by member number and date of birth, and only while a contract is active.
- **Guessing:** a wrong number and a wrong birth date give the same answer. After 10 unconfirmed people in 15 minutes the clinic must wait, even with the right details.
- **What a clinic sees:** the outcome, the reason, the plan's name and the member's share.
- **Sign-in reset:** an administrator can start it, but the link goes to the person, works once and lasts one hour. It is refused for anyone who also belongs to another organization or is an insured member. Otherwise one administrator could take over an account that reaches someone else's data.
- **Limit:** a busy clinic with many typing mistakes may have to wait 15 minutes.

## ADR-020: Claims
- **Steps:** twelve allowed steps, each open to one side only. C# and the database both check them.
- **Start:** a claim can start only from the clinic's own coverage check, less than 24 hours old, for an enrolled person. The clinic never needs access to member records.
- **Submitted is final.** A question from the insurer opens a new version; earlier versions stay readable. The insurer does not see drafts.
- **People acting together:** each step locks the claim and carries the version the person saw. Creating and submitting twice has the effect of once.
- **Decisions:** the reviewer sets an amount per service; the server works out the outcome and every total. An amount can never exceed the claim or the plan's price, and is zero when the rules give no clear yes. A decision is never edited; an appeal adds another.
- **Separation of duties:** only the reviewer who took the claim decides it. The same person never decides it twice, and never decides a claim about themselves.
- **Yearly limit:** an approval sets the insurer's part aside. The database refuses to go over the limit, even when two reviewers approve at the same moment. An appeal releases the old amount and sets aside the new one.
- **Appeals:** the clinic now; the member with their own pages in Phase 06. Never the reviewer. This settles the difference between docs/03 and docs/08.
- **Privacy:** the clinic does not see the plan's price list or the reviewer's name. Notices hold no personal detail. Only reviewers, not other insurer staff, can open documents.
- **Rollback:** new rules arrive as new migrations; decisions keep their rule version.

## ADR-021: Documents and virus scanning
- **Type:** decided from the first bytes of the file. The name and the type claimed by the browser are not trusted; names are cleaned and get the real extension.
- **Locked until clean:** nobody can open a file before the scanner clearly says it is clean. A stopped, slow, confused or out-of-date scanner (virus list older than 7 days) means the file stays locked. Infected files are destroyed at once.
- **Storage:** outside the project and the website, encrypted per document, readable only by the owner's account. A file altered on disk is refused.
- **Opening:** always a download, never shown inside our pages, and recorded each time.
- **Scanner:** ClamAV 1.5.5, in its own container and network, without access to the database. It is free software under the GPL, runs as a separate program and is not part of our code.
- **Limits:** scanning cannot find every threat. Page limits and safe reading of file contents come with document reading in Phase 07.
- **Alternatives:** online scanning services (would send medical files to others); no scanning (unsafe).

## ADR-022: Second approval
- **Decision:** when the insurer would pay more than a set amount, a second reviewer must agree. The amount starts at NGN 250,000 and the insurer's administrator can change it. Exactly that amount still needs one reviewer.
- **Fixed at decision time:** each decision stores whether it needs a second approval. A later change of the amount does not affect it.
- **Hidden until agreed:** the clinic sees the claim as under review. The insurer's part of the yearly limit is set aside from the first decision.
- **Disagreement:** a written reason is required and the claim returns to review. The earlier decision stays in the history.
- **Appeals:** both earlier reviewers are excluded, so an appeal of a large claim that is large again needs four reviewers in total.
- **Solves:** TR-30. **Limit:** two reviewers working together dishonestly are not stopped, only recorded.

## ADR-023: Simulated payments, ledger and reconciliation
- **Pretend only:** the only payment service is our own simulation. References start with `SIMULATED-`. A test fails if another payment service is added.
- **Two officers:** one prepares, another authorizes. This also applies to reversals. Anyone who reviewed the claim, or is the insured member, is excluded, even after changing role.
- **When payable:** approved claims at once; partly approved ones when the clinic accepts, or after 14 days without an appeal. An accepted or paid claim cannot be appealed.
- **Paid once:** we save "sending" before calling the service, and the payment's ID is the key the service uses to recognize repeats. A missing answer is never treated as a refusal: an officer asks what happened. "Not found" is not believed during the first minute.
- **Ledger:** every payment writes two entries that add up to zero. Entries can only be added. The database checks the balance when each transaction finishes.
- **Reversal:** a new, opposite payment with a written reason. The original stays. The member's yearly limit is given back. A reversed claim is finished and cannot be paid again.
- **Reconciliation:** compares our payments with the service's books and lists four kinds of difference. It never corrects anything by itself.
- **Simulated problems:** amounts ending in .13 are refused the first time; amounts ending in .77 are paid but the answer is lost.
- **Claim steps:** now 26, replacing the twelve in ADR-020. C# and the database both check them.
- **Rollback:** forward only, through new migrations.

## ADR-024: Members
- **Joining:** the insurer's administrator sends a link tied to one insurance record and one email. It works once, for 3 days, and only the newest link counts. The administrator can end the access, but cannot connect a person by hand.
- **Two-step sign-in** is required before a member sees anything.
- **Prepared views:** members cannot read the working tables at all. Database functions starting with `my_` return only their own records, without documents, prices, reviewer names, payment references or internal steps. "Waiting for a second reviewer" looks like "being reviewed", and the amount set aside by such a decision is left out of the used limit, because it would give the decision away.
- **Appeal:** a member may appeal a refused or partly approved claim until a payment is prepared, even after the clinic accepted. The appeal cancels that acceptance, so a new partial approval must be accepted again. A reviewer who has not decided the claim before takes it.
- **History order:** steps are sorted by the claim's version, not by time, because a computer's clock can jump back.
- **Limit:** a member who loses password, phone and recovery codes cannot be reset. The insurer can end the access and invite a new email address.
- **Rollback:** forward only. Removing the `my_` functions closes the member pages without touching claims.

## ADR-025: Platform, activity record and suspension
- **Operator:** sees organizations, numbers of staff and claims, and system health. There is no emergency ("break-glass") access to members, claims or documents (owner decision). FR-15 mentions it; it needs a new decision if support ever requires it.
- **Suspension** takes effect on the next request, also for people already signed in. A payment that is being sent at that moment stays open and can be checked after the organization is restored. Members keep reading their own records.
- **Only administrator:** the operator may start a sign-in reset for an organization's only administrator, if that person belongs nowhere else. The link goes to that person and is never shown to the operator (TR-21).
- **Activity record:** administrators and auditors read their own organization's entries. Our own staff are named; an insured person is not. Only two settings may store an old and a new value; the database refuses details on any other entry.
- **Home pages:** every number is counted at that moment under the same database rules as the lists. A clinic's number "with the insurer" includes claims waiting for a second approval, so nothing hidden can be calculated from it.

## ADR-026: Browser tests
- **Decision:** Playwright 1.66.1 (Apache 2.0) and axe 4.14.1 (MPL 2.0), test tools only, free, approved by the owner. They are never part of the website.
- **What runs:** `scripts/test-browser.sh` starts its own API and website on free ports with the test database, follows one claim with ten fictional people, checks refusals, three screen sizes, contrast, labels and the keyboard, and searches the API log for private details.
- **No retries:** a test that fails now and then is a finding.
- **No recordings:** videos, traces and screenshots are off, because they could keep passwords.
- **Browser:** Chromium only. Safari and Firefox are not tested automatically.

## ADR-027: Hints
- **Purpose:** point at things worth a closer look. A hint is not proof. The words fraud and suspicious are not used, and a test checks that.
- **Who sees them:** the insurer's reviewers and auditors. Clinics and members do not, in pages, API and database. Words read from documents are for reviewers only.
- **Clear rules** (`HintRules`, version hints-1): same bill twice, similar bill, price from 1.7 times the plan, eight earlier visits in 30 days, amount within 10% below the second-approval limit, one bill in parts, document differs, document not readable. Only claims of the same member at the same insurer are compared.
- **Strong hints** (same bill twice, price from 2 times, one bill in parts, another member or a lower total on a typed document) need a note and "useful" or "not useful" from the reviewer who holds the claim. The database refuses the decision before that. Afterwards the reviewer is free to approve.
- **Learned score:** logistic regression, stored as plain numbers with a checksum. It gets nine numbers and no names. It is shown because it passed the bar written down beforehand (see the evaluation), always as a weak hint; the database refuses a strong one.
- **Honest limits:** trained and tested on made-up claims only. The first evaluation was discarded because the model had learned an accident of the made-up data. In a second, different made-up world its lead shrinks.
- **Same rules twice:** C# for people, Python for the evaluation. `ai-services/contract/hint-cases.json` is checked by both.
- **Auditors** also see how often hints helped, and how many decisions ended just below the second-approval limit (TR-30).
- **Rollback:** stop the worker by removing `ConnectionStrings:Worker`. Existing strong hints still need an answer.

## ADR-028: Sealed reading and background work
- **Why a container:** the computer's Python is too old for current versions, and files from outside should be opened as far away from our data as possible.
- **Sealed:** no internet, no name lookups, no database, read-only, no administrator rights, limited memory and processes. Each document is read in its own process with its own limits and at most 120 seconds. `scripts/test-ai-service.sh` tries to break out.
- **The door:** Docker cannot open a port on a network without internet, so a second very small container passes connections inwards, only from 127.0.0.1:8072.
- **Key:** a shared secret in a private file. The API refuses to send documents to any address other than 127.0.0.1.
- **Trust nothing back:** the API checks the form of every value and needs its page and exact words. One wrong part rejects the whole answer.
- **No guessing:** missing, contradicting or doubtful values are reported as not found or unclear.
- **Work list:** a database trigger adds the work in the same transaction as the submission. A lease of five minutes, five attempts, longer pauses each time; a stopped service does not count as an attempt. A reviewer can start again.
- **Worker's account:** `zubeclaim_worker` has no rights on any table. It may call five functions, and none can change a claim, a decision or a payment.
- **Reading:** pypdf and PDFium for typed text, Tesseract 5.5 for pictures. Printed English, up to 50 pages, 10 MB.
- **Alternatives:** reading inside the API (a hostile file would run next to our keys); online services (would send medical documents away).

## ADR-029: Assistants
- **Order:** orchestrator, eligibility, validation, documentation, documents, risk, writer. The first six state facts with exact code. Only the writer may ask a language model. The eighth, analytics, answers questions about totals. Payment problems are covered by the safe questions and the comparison of Phase 05; there is no separate settlement assistant with its own rights.
- **Framework:** Microsoft.Agents.AI.Workflows 1.29.0 (MIT). In a trial outside the project it ran without a network, continued after a crash and had no known vulnerabilities. It only runs our steps: no assistant can choose the next step or a tool.
- **Facts only:** the model sees numbered sentences made by our code: codes that are in the plan, amounts, counts and rule results. Never a name, a person's number, a date, a document text, or anything typed by a clinic. A service code that is not in the plan becomes "Unlisted service 1".
- **Check:** every sentence must name its facts, use only their numbers, not contradict them, and not decide, advise or accuse. One bad sentence rejects the whole text. After three tries the built-in summary is shown, with the reason. Important facts the model left out are added in our own words.
- **On request only,** by a reviewer; auditors may read. The page always says who wrote it.
- **Crash:** the finished text is saved with the step, so nothing is paid twice.
- **Questions:** a fixed list of nine totals and seven periods. A typed question is first understood by our own code; a model may only choose from the same list. Only words from our own word list can be sent, and a question with a member number, email or long number is stopped. When unsure, it asks back instead of guessing.
- **Limit of the check:** it proves sources and numbers, not good judgement. A sentence can be true and still put the weight in the wrong place.

## ADR-030: Language models and money
- **Off by default.** Live use needs three things: the owner's switch, the key file, and money left in the limits.
- **Routing by difficulty:** Light for questions (mistral-5-nano), Normal for summaries (claude-haiku-5.5), Hard for many services or contradictions (glm-5.3). Models and highest prices are settings; a price above 5 dollars per million tokens stops the program at start.
- **Limits in the database:** 40 calls and 0.05 dollars in 24 hours, 0.20 dollars in total. The highest possible cost is reserved before sending; an unknown cost counts in full. The program cannot raise the limits; the owner does, with `scripts/assistants.sh limits`. A credit limit on the OpenRouter key itself is the third fence.
- **Privacy:** requests go to one fixed address and allow only companies that keep nothing (`zdr`, `data_collection: deny`) and stay below our highest price. This relies on the promises of OpenRouter and those companies; we cannot check them.
- **Key:** a file outside the project that only the owner's account can read. It is not a setting, is never logged, and never reaches the website. Tests search the built website for it.
- **Cost book:** each call with model, company, tokens, cost and time, and not one word of its content.
- **Why paid models:** the owner chose cheap, good paid models instead of free ones, because free models change often and many keep data.

## ADR-031: Eye care product and design system
- **Decision:** ZubeClaim AI specializes in eye care insurance. The upgrade is a change between Phase 08 and Phase 09, in five slices with separate approvals: UX-01 design, UX-02 account requests, EC-01a benefits, EC-01b benefits before care, EC-01c authorization.
- **UX-01 changes only the website.** No API address, rule, table or permission changed.
- **Create account** explains the invitation process. It has no form, because we cannot receive a request yet.
- **System status** moved from the home page to the sign-in page, and says only whether the service is available.
- **Final steps** ask in our own dialog, built on the browser's `dialog` element, instead of the browser's plain question box.
- **Filters in the claims list** work on the newest 200 claims that the API sends, and say so.
- **No new packages.** The font is one file with its licence. Icons are our own.
- **Alternatives:** a component library (more code to trust and update); a separate marketing site (a second system to secure).
- **Rollback:** revert the UX-01 commits. No data is affected.

## ADR-032: Requests for access
- **Decision:** eye clinics, hospitals, HMOs and insurers can ask for an account on the website. The platform operator checks the organization outside the system and approves or refuses. Approval creates the organization and the usual invitation for its first administrator, all in one transaction. Insured members still need their insurer's invitation.
- **A request gives nothing.** It has no role, no status and no file. Extra fields are ignored.
- **The check is a person's work.** The operator must say how it was done, from a fixed list, also when adding an organization without a request. The page warns not to use the contact details typed in the request, and shows an existing organization with a similar name.
- **Table without access:** the API's database account has no rights on `access_requests` and works only through functions. The visitor's function can add; the others need the platform operator.
- **Same answer for everybody:** a repeated request and a known email get the same answer as a new one. Only a full list (100 open), too many requests (3 an hour per caller) and a closed form are told, and then nothing was stored.
- **Personal details** are deleted 30 days after an answer, or after 30 days without one. The background worker does this every hour.
- **First invitation again:** the operator can send a new one while nobody has joined. It ends the earlier links. The database now refuses an operator's invitation into an organization that already has staff; before, only our program did.
- **Switch:** `AccessRequests:Enabled`. Off means the form says that requests are closed.
- **Alternatives:** automatic accounts (anybody could pretend to be a clinic); a CAPTCHA service (sends visitors' data to another company); a status page (would show who asked).
- **Limits:** the software cannot prove who somebody is. No email service, so the operator contacts the applicant. One person approves; a second approval can be added before real use. A flood could fill the 100 places and block honest requests until the operator clears them.
- **Rollback:** switch the form off. The database goes forward only.

## ADR-033: Eye care benefits
- **Benefit:** a group of services in one plan version that share limits: the most the insurer pays in the plan period, and pieces in a number of months. Both are optional. A service belongs to one benefit or to none. A category, such as frames or medication, only sorts and explains.
- **Order of calculation:** price limit, member's share, benefit limit, yearly limit. The rule version is now 2026.2. Plans without benefits give exactly the results of 2026.1.
- **Member's share:** a percentage, or a fixed amount once per service line and never more than the line.
- **What counts:** the insurer's part counts against the money limit. Pieces count for "how often"; part of a piece counts as a whole one. Every period that includes the date of service must hold, before and after it.
- **Renewal:** pieces are counted by the benefit's code at the same insurer, also in a new plan version. Money starts again with each version.
- **First decided, first served.** A reviewer cannot go over a limit.
- **The database records each use** with a trigger when a decision line is saved, refuses more than what is left (ZC006), and gives it back after a newer decision, a second reviewer's refusal or a reversed payment. Our program can only read uses.
- **Shared benefits on one claim:** the page suggests amounts in the order of the lines. The reviewer may move money between them; together they must fit.
- **What the clinic learns:** "used up" or "covered in part", without figures, dates or places. Decisions that wait for a second reviewer are not counted in this answer, because "used up" would reveal them. The answer can therefore be too friendly for a while; the decision itself always counts everything.
- **Published plans stay final.** To change limits, make a new version; it can be copied from an earlier one.
- **Alternatives:** counting in our program only (one forgotten place breaks the limit); limits per service only ("glasses" could not share a sum); a rules language for insurers (harder to test and explain).
- **Limits:** services decided before this change are not counted. A service cannot share a money limit with one group and count pieces in another. "Needs authorization" came with EC-01c (ADR-035).
- **Rollback:** publish plans without benefits. The database goes forward only.

## ADR-034: Benefits before care
- **Decision:** with member number, birth date and an active contract, clinic staff see all eye care benefits of one person on one date: covered or not, the patient's share, the plan's price limit, what is left, and what is not included. The simple check for one service stays, because it reveals less.
- **Changes ADR-019 and ADR-020:** price limits and remaining amounts of a confirmed person are no longer hidden from the clinic. The owner decided this, because "frames up to NGN 50,000" is what a patient must know before care.
- **Still hidden from the clinic:** when and where a benefit was used, when it is free again, and decisions that wait for a second reviewer. The page always says that amounts can change, so the sentence gives no hint.
- **Two-step sign-in** is required, also for ordinary clinic staff.
- **Recorded first, answered second:** the database function takes the ID of the recorded question, for the same person, clinic and contract, within 24 hours. Without a record there is no answer.
- **Limits:** 10 unconfirmed people in 15 minutes, shared with the simple check, and 100 overviews an hour per clinic. `BenefitOverview:Enabled` switches the page off.
- **The patient** sees what is left, from which day a used-up benefit is free again, and which clinics asked in the last 12 months. Staff names are not shown.
- **Yearly limit:** the check before care now includes it (rule version 2026.3). Before, a clinic could read "Covered" with nothing left for the year. Decisions on claims always kept the limit.
- **One calculation:** the overview, the simple check and the claim use the same rules.
- **Alternatives:** "enough or not enough" instead of amounts (clinics would still phone); the patient shows the page on a phone (not everybody has one).
- **Limits of the decision:** the software cannot know whether the patient is present. Remaining amounts tell that earlier care was paid. Real patient data needs a legal review of this page.
- **Rollback:** switch the page off. The database goes forward only.

## ADR-035: Authorization before treatment
- **Decision:** a plan version can say that a service needs the insurer's agreement before treatment. A clinic asks on screen, from a coverage check it has just made. The insurer's claims reviewers answer: approve, approve part, refuse or ask. A person always decides, and AI has no part in it.
- **Steps:** Requested, UnderReview, NeedsInformation, AwaitingSecondApproval, Approved, PartiallyApproved, Refused, Cancelled. "Used" and "no longer set aside" follow from the claim and the date, so nothing has to change a state at midnight.
- **An approval is not a payment.** The claim is still decided by a person, with cover checked again. It never gets more than the plan allows, and never more than was agreed: pieces, price for one, and amount.
- **Without a fitting authorization the plan allows nothing** for such a service (rule version 2026.4). Clinic and insurer see which service is missing one, before the claim is sent.
- **The code is a name, not a key.** `DEMO-AUTH-` and ten random characters. The claim must have the same clinic, person, enrollment and a date inside the validity. One authorization belongs to one claim; a unique index keeps that.
- **The benefit is set aside.** The database writes the hold together with the decision and counts it for benefits and the yearly limit. The decision on the claim takes its place, so nothing counts twice. The functions look at the date themselves; the hourly clean-up only tidies.
- **Dates:** valid from the day of the request, because care must never wait, for 30 days after the answer. The insurer can choose 7 to 90. The planned day always counts, and the end of the person's enrollment is the latest day. The hold ends 14 days after that. A claim sent in time keeps the hold until it is decided.
- **Urgent care:** the clinic may ask up to 14 days after treatment, with a reason. Such an approval counts only for that day. It is never automatic.
- **People:** the same reviewer may decide the request and later the claim; payment stays with two other officers. Large amounts need two reviewers, by the same setting as claims. After a refusal, another reviewer decides about the same service for the same person for 90 days.
- **What the clinic does not learn:** that a second reviewer is being asked, and what the plan would have allowed. Cancelling works in that state too, because a refusal would tell.
- **The insured person** sees clinic, services, answer, explanation, code and dates. Not the clinic's reason and no staff names.
- **Published plans stay final.** Only new plan versions can ask for authorizations.
- **Alternatives:** using claims with a flag (two different decisions in one record); trusting the code alone (a copied code would work); setting nothing aside (two approvals could promise the same last frame).
- **Limits:** no attached files yet; an insurer cannot withdraw an approval; no connection to a real HMO. Real validity periods and rules for urgent care need an insurer and a lawyer.
- **Rollback:** publish plans without such services. The database goes forward only.

## ADR-036: Honest optical limits
- **Context:** published Nigerian plans give glasses inside a limit for all eye care, often once in two years. We had one benefit per service, money per plan version, and pieces. A pair on one claim looked like three uses, and a renewal started the money again.
- **Pairs are counted by their parts.** One pair is one frame and two lenses. Frames and lenses are counted separately, over all claims and clinics, by date of service. Complete glasses use one frame and two lenses. What is left of a pair can be used later. The first draft, "one claim is one use", was wrong: five pairs on one claim would have been one use, and one pair billed in two visits would have been two. The owner corrected it.
- **Extras,** such as a coating, use money only, and only together with a paid lens on the same claim.
- **Two levels of limits, and the yearly limit.** A larger limit counts money only. The smallest rest decides. Deeper levels were left out, because no published plan we found needs them.
- **Money can run for a number of months** instead of a plan version. It then continues across renewals.
- **A renewal must not forget by accident.** A benefit can name the codes it continues. Before publishing, the system lists every limit that would start again. Publishing then needs a clear yes, and that yes is in the activity record.
- **A new larger limit** counts from the first day of its plan version. Care before that day was decided without it and is not judged again. The insurer must say whether the limit is new or continues; the system never guesses. Introduced in the middle of a year, it gives its full amount from that day. If an insurer wants a part of it, it enters a smaller amount.
- **The eye** (right OD, left OS, both OU, not applicable) is a label. It never raises a limit. An approval for one eye does not fit the other. The same service for the same eye twice on one claim is refused. Both eyes and one eye, or complete glasses and their parts, are pointed out to a person, without accusing anybody. No prescription values are stored.

**Our own product choices, not general HMO rules.** An insurer must confirm them before real use:
| Question | Our choice |
|---|---|
| The insurer pays part of a frame or lens | It uses up the whole piece |
| The patient pays a piece alone | It uses nothing of the pair. Older kinds of benefits keep their rule |
| The money is not enough | From top to bottom of the claim, extras last. The reviewer may divide it differently within the limits |
| Frame today, lenses in a year | Each is free again 24 months after its own date |
| A clinic charges another price than its neighbour | One price per plan for all clinics (owner, unconfirmed) |
| "Two years" | Counted from the date of service to the same day 24 months later; at the end of a shorter month, its last day |

- **Security:** one database function, `benefit_room`, counts all levels for checks, claims, approvals, hints and pages. The same lock per patient and insurer as before. Triggers refuse more than what is left, a missing eye, a coating without a lens, and nonsense in a plan, also without our program.
- **Migration:** every new column may stay empty. Existing plans calculate exactly as before, which 150 random cases compare with the old function. Rule version 2026.5, hint rules `hints-2`. The learned model was not changed.
- **Limits:** use under a plan or a benefit code that nobody named is not found. An administrator can still start a limit again on purpose. Whether glasses were really handed over is not known.
- **Rollback:** publish plans without the new settings. The database goes forward only.

## ADR-037: One visit, and several authorizations for one claim
- **Context:** the coverage check, the requests before treatment and the claim were not connected, and staff typed services again and again. A claim could use only one authorization, although a doctor may order more during the visit.
- **Decision:** a visit is one patient, one clinic and one day of care. It connects these parts and decides nothing. Services are chosen from the plan; the clinic types its own price once. The claim is filled from the visit and then stands alone. Sending the claim ends the visit.
- **Several authorizations:** each claim can use several, and each authorization belongs to one claim, kept by a unique rule in the database. If two fit the same service, the clinic chooses. Without a choice that service gets nothing; the system never guesses.
- **Who sees it:** only the clinic. The insurer and the patient see requests and claims, as before.
- **Time:** usable until 14 days after care, the same time as for a late request. A coverage check is still good for 24 hours only. It can be repeated without the birth date for the patient of an open visit; this is recorded, counts towards the hourly limit, and the patient sees it.
- **Closing:** refused while a request or an approval is unused, so that no benefit stays blocked for nothing.
- **No prices from us:** the list of services shows no plan prices. Otherwise clinics might simply charge the plan's maximum, and staff without two-step sign-in would see the price list.
- **Referral:** who sent the patient and when, in the claim's note. No medical reason.
- **Alternatives:** the claim as the visit (no place for work before a claim); several claims for a visit (looks like a split bill); one link per claim with a longer list (the database could not keep "one authorization, one claim").
- **Migration:** all links were copied into a new table and compared before the old column was removed. If anything differed, the migration would have stopped. Rules for amounts did not change.
- **Duplicates:** drafts now live longer, so the hint about the same bill twice also compares with claims that were created later but looked at before.
- **Limits:** care on another day needs a new visit; a service outside the plan is added on the claim; a service forgotten after sending needs another claim, as before.
- **Rollback:** the button "Start a claim" still works without visits. The database goes forward only.

## ADR-038: Verified parents and guardians (EC-02 S2b)
**Status:** approved with the S2 plan, 30 December 2026 (decisions G5 to G7). Built and accepted by the owner on 31 December 2026.

**Decision:** an insurer's administrator can link one adult member to one child under 18 of the same insurer, after looking at a birth certificate, a court paper or the family plan records. The adult then sees the child's cover, requests, claims and which clinics asked, and can appeal for the child.
- **A separate context.** `my_members()` still means only the person. A page about a child sets the child in the transaction, and `viewed_members()` gives that child only if a valid link exists. So the person's own pages can never mix with a child's, and the setting alone opens nothing.
- **The link belongs to a person,** not to an insurance record. It works only while the same account holds the parent's record. When the insurer ends that account, the links end too.
- **It stops by itself** on the 18th birthday, calculated from the date on every request. No job has to run. Somebody born on 29 February turns 18 on 28 February.
- **No self-service.** An administrator cannot make a link for their own account. Two-step sign-in is required.
- **Staff who are parents:** nobody decides, confirms or pays a claim or an authorization of their own child (`concerns_me`). This stays true after the link has ended.
- **Appeals** say "by a parent or guardian" to everybody, without a name.

**Why not the easy way:** adding children to `my_members()` would have been one line. It would also have mixed two people's money and claims on one page, and would have let every later function that asks "is this me?" answer wrongly.

**Consequences:** one administrator is enough (G6), so a wrong link is possible; it is recorded and can be ended at once. Guardians without cover from the same insurer have no access. Privacy of teenagers and separated parents need a lawyer before real data.

## ADR-039: Answers of insurers outside ZubeClaim (EC-02 S3)
**Status:** approved with the S3 plan, 31 December 2026 (decisions H1 to H7). Built and accepted by the owner on 31 December 2026.

**Context:** no HMO with a public interface was found. Clinics already get answers by telephone, email, letter and portals, and keep them on paper.

**Decision:** a clinic can write down what an outside insurer said: its own file number and the patient's initials, services, amount, last day, the insurer's number, who answered, when and how. ZubeClaim cannot know whether the insurer said it, so it never says "approved". Every page says "Recorded by your clinic".
- **Four states:** not checked, checked, doubtful, ended. A colleague checks by comparing a safe document, looking in the portal, or calling back with a name and a time. Whoever wrote it down or added a file cannot check. With one employee it stays "not checked", and care is never blocked.
- **Facts never change.** A mistake is ended with a reason and written down again. Safe proof cannot be removed. The database writes the history itself.
- **Separate tables** that point only to the clinic and to each other. There is no column for a decision, a payment, an authorization or a claim.
- **An insurer on ZubeClaim with a contract cannot be "outside".** Otherwise a clinic could write its own yes beside a real no. A clinic without a contract is not told that a name exists here.
- **Made-up data:** names of insurers start with "ZC-Fictional". No field for a full name or birth date. Exactly 11 digits, as in a NIN or a phone number, are refused in every text and never kept in a file name.
- **Files** use the same protection as documents of claims; that code is now shared (`ProtectedFiles`).
- **One list:** `/work` joins authorizations, claims and outside records, and marks the last.

**Alternatives:** pretend insurers on ZubeClaim, run by the clinic (the clinic would approve itself); a free note (nothing to check); waiting for partners (the product stays useless alone).

**Consequences:** two dishonest colleagues can still invent an answer; the history shows both. The patient does not see these records. How long they may be kept is a question for a lawyer before real data. S6 can compare the amount with what arrived.

## ADR-040: Duties at a clinic, and one list of work (EC-02 S4a)
**Status:** approved with the S4 plan, 31 December 2026 (decisions J1 to J8). Built and accepted by the owner on 31 December 2026. The answer clock belongs to S4b.

**Context:** every clinic employee could open every claim, medical reason and document. 46 addresses and about 25 database rules treated all clinic staff alike.

**Decision:** three fixed duties beside the role: front desk (1), insurance desk (2) and billing (4). A person has one or several. They are kept as one number in the membership.
- **One question in one place.** `app.clinic_may(duties)` answers for the database, `Actor.RequireDuty` for the services, and policies for the addresses. Each of the three would stop a mistake in the others.
- **On top, not instead.** The database rules are *restrictive* policies: an extra condition on every older rule. No accepted rule was rewritten, so none could get weaker.
- **Reasons, notes, services and documents** belong to the insurance desk. The front desk sees where a request stands (`visit_requests`). Billing sees totals and decisions in numbers (`claim_totals`, `claim_money`). Both come from functions that do not contain the other columns.
- **Nobody loses anything on the day of the update.** Everybody who works at a clinic keeps all three duties. A new employee starts at the front desk; the first administrator has all three.
- **Two-step sign-in** for the insurance desk and billing.
- **Administrators** may give duties to themselves (`set_my_duties`), and it is recorded. Nobody else changes their own. The last insurance desk duty cannot be taken away, but suspending somebody always works.
- **Work list.** `work_list` shows every duty where things stand, without reasons, codes or amounts, and names the next step. Taking work shows who is on it. It never blocks a colleague. When somebody is suspended or loses a duty, the work is free again.

**Alternatives:** more roles (one for every mix of duties); freely designed roles (nobody can test them all); hiding things only on the website (anybody could ask the API directly).

**Consequences:** the front desk still sees service names, because it types them, and a name can hint at an illness. Questions about totals need the insurance desk duty, because they are counted from claims. Several branches in one list come later.

## ADR-041: Cost estimates, and "Is this claim complete?" (EC-02 S5)
**Status:** approved with the S5 plan, 31 December 2026 (decisions L1 to L8). Built, and accepted by the owner on 1 January 2027.

**Context:** a patient learned the price only at the end. The clinic saw what is left of a benefit, but had to calculate the patient's share of a whole pair of glasses by hand. Gaps in a claim came to light after it was sent.

**Decision:**
- **An estimate is a statement, never an entitlement.** It sets nothing aside. No function about claims, approvals or payments reads it; a test looks for that.
- **The calculation of claims, asked earlier** (`LineAllowance.WorkAll`), then the yearly limit. The facts come from one new database function, `care_facts`.
- **Careful first:** a service that still needs the insurer's yes counts as paid by the patient. The better case stands beside it.
- **A visit's own approvals do not count against it.** `active_holds` leaves them out when a visit asks, as it already did for a claim that uses them.
- **Written once.** 24 hours or any change of the visit end it. The number of services is fixed with it, so nothing can be added later.
- **At most one other choice,** built and shown in the same way. The cheaper one for the patient stands first.
- **The clinic writes down the choice.** No signature. The other choice then becomes the services of the visit.
- **Two-step sign-in,** also at the front desk, because the amounts show what is left (ADR-034). Each estimate is a recorded question about cover, counts towards the hourly limit, and the patient sees it.
- **The patient or a verified parent sees it, the insurer does not.**
- **The check of a claim is advice** by fixed rules. Only what stopped a claim before stops it now: no services, an unscanned file, a missing eye. If the coverage check is older than 24 hours, it says nothing about prices and limits; otherwise an old draft would be a window into the patient's cover.

**Alternatives:** store the amount as binding (wrong as soon as another clinic treats the patient); a separate calculation (two truths); a language model that reads the claim (cost, and it could sound like a decision); a PDF library (the browser prints).

**Consequences:** the estimate can be too friendly, because a decision that waits for a second reviewer stays secret. What the clinic really charges for the part above the plan's limit is its own matter.

## ADR-042: Waiting for an insurer, files on a request, and taking an approval back (EC-02 S4b)
**Status:** approved with the S4b plan, 31 December 2026 (decisions K1 to K8). Built and accepted by the owner on 31 December 2026. ADR-041 describes S5.

**Context:** a clinic that had asked saw only "waiting". Nobody knew how long, there was no place to write down that the patient could not wait, medical proof went by other ways, and an approval given by mistake could not be corrected.

**Decision:**
- **The clock is a calculation, not a timer.** `answer_clock` adds up, from the history, the time in which it was the insurer's turn. A question to the clinic pauses it; the answer continues with what is left. No background job, and nothing happens when the time ends, except that both sides see it.
- **Silence is never a yes.** No state changes, no benefit is set aside, no claim is paid.
- **The time belongs to the insurer:** 1 hour by default, 1 to 24 possible, also at night and on weekends. It is copied into each request, so a later change does not touch what was asked before. Requests from before this part have no clock. We never call it "the law"; the text of the NHIA's rule was not read.
- **"Treated without an answer" is a note** by the insurance desk: urgent care at any time, no answer only after the time is over. It cannot be deleted, only marked as a mistake.
- **Files** use the protection of claim documents. Only the clinic's insurance desk and that insurer's reviewers open them. A new file changes the version, so nobody decides without having had the chance to see it. A safe file stays.
- **Taking an approval back:** unused, before the day of care, not after treatment was noted, always with a reason. If two reviewers approved it, a second one must agree.
- **A second reviewer stays secret,** also in the clock, in refusals and when a withdrawal is asked.

**Alternatives:** approval by silence (a computer would decide); working hours and holidays (every insurer has others); a stored end time (wrong after each pause); a job that marks late requests (one more thing that can stop).

**Consequences:** nobody is told by SMS or email. Nothing is reported to an authority. An approval counts from the day of the request, so a patient may be treated before the planned day; linking the approval to a claim draft protects it from being taken back.

## ADR-043: Money for clinics: what is unpaid, and what arrived (EC-02 S6a and S6b)
**Status:** approved with the S6 plan, 1 January 2027 (decisions M1 to M8). S6a and S6b (outside insurers) are built, and accepted by the owner on 1 January 2027.

**Context:** a clinic saw each claim alone. Nobody could say how much is unpaid, how old it is, or whether the right amount arrived. The insurer's side already compares its own payments; the clinic had nothing of its own.

**Decision:**
- **A note is not a payment.** `received_payments` is the clinic's own statement. It changes no claim, decision, payment or ledger entry, and nothing that decides or pays reads it; a test looks for that. The pages say "noted as arrived", never "paid".
- **Three groups that are never added up:** with the insurer (billed), the clinic's turn (billed or offered), agreed but not arrived (the insurer's part). Within a group the ages add up to the total.
- **Age counts from the day the claim was first sent.** Questions and appeals do not make it younger.
- **An offered part counts as agreed** once the clinic accepted it, or 14 days after the decision, as for payments.
- **Nothing is filled in.** The expected amount stands beside the field, so that nobody confirms without looking.
- **Written once.** A mistake is taken back with a reason and a name, and written again. The number of claims is fixed with the note, and together they are never more than what arrived.
- **The same money twice** is pointed out: same insurer, same amount, and the same reference, or the same day if there is no reference. A person decides.
- **Only the duty Billing,** with two-step sign-in. The first page has sums only; patients are on the second.
- **Fair numbers:** the last 12 months, always with the number of answers, no ranking, and without the time in which the clinic had to answer.
- **A second reviewer stays secret,** also in sums, reasons and waiting times.
- **Outside insurers (S6b):** nothing is expected without the clinic's note "bill sent". Then the smaller of the bill and the amount the insurer named is expected, and its age counts from the day of the bill. One bill for each record. A bill with noted money cannot be taken back. The three tables `outside_bills`, `outside_payments` and `outside_payment_parts` stay inside the outside records (ADR-039), and their sums are never added to those about claims. Billing sees the file number, and no initials or services.
- **New outside records can hold** when the clinic asked and why the insurer did not say yes. Both are optional, and answers without them are counted openly as "without".

**Alternatives:** put received money into the ledger (mixes the clinic's word with the insurer's books); take over the insurer's simulated payment as "arrived" (then nothing could ever differ); let a note be edited (a missing amount could quietly disappear); write off small differences (that is bookkeeping); one table for native and outside insurers (the outside records must stay unconnected, ADR-039).

**Consequences:** the clinic types what it sees on its statement. A dishonest employee can write a false note, but the name stays on it. A missing amount stays in the list until it arrives.

## New ADR template
ID, date, status, context, considered alternatives, decision, security/privacy impact, cost/licensing, migration/rollback, tests, owner approval. Do not mark proposed decisions finalized without owner review where needed.
