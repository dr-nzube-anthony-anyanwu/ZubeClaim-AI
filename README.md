# ZubeClaim AI™
**Clearer coverage. Smarter claims. Better vision.**

ZubeClaim AI is an eye care insurance and claims platform, designed for Nigeria first. Eye clinics, HMOs and insured members work on the same claim, from the coverage check to the payment. The computer reads documents and points things out. **People make every decision.**

Built by ZubeVision Technologies Ltd, founded by Dr. Anthony Anyanwu.

> **This is a portfolio project.** All people, clinics, insurers and claims are made up, and all payments are simulated. It runs only on the developer's own computer. It is not ready for real patients or real money, and it claims no certification or legal compliance.

**Status:** phases 00 to 08 of 10 are complete and accepted, and so are the eye care upgrade and the expansion EC-02. Phase 09, an Android app with every function of the website, is [planned](evidence/phase-09/README.md); nothing of it is built. See [PHASE-STATUS.md](PHASE-STATUS.md).

| Step | What it added |
|---|---|
| Phases 00 to 08 | Sign-in, plans, claims, simulated payments, pages for every role, document reading, hints and summaries |
| Eye care upgrade | A new design, requests for access, eye care benefits with limits, all benefits before care, authorization before treatment |
| EC-02 | Honest limits for glasses, one connected visit, access for parents, insurers outside ZubeClaim, duties and one list of work, waiting times, cost estimates, and unpaid money for clinics |

## What it does
| Who | What they can do |
|---|---|
| Clinic: front desk | Check cover, see all eye care benefits of a confirmed patient, open a visit, type services once, and make a cost estimate |
| Clinic: insurance desk | The same, and ask for authorization, send claims with documents, check whether a claim is complete, answer questions, appeal, and write down what insurers outside ZubeClaim said |
| Clinic: billing | See amounts and decisions, accept a partly approved amount, see what is unpaid and how old it is, and note money that arrived. No medical reasons and no documents |
| Clinic: administrator | Invite staff and give each person one or more of these duties |
| Insurer: administrator | Manage plans, prices, contracts, members and staff, and choose which services need authorization; link verified parents to children; set how fast the insurer answers |
| Insurer: claims reviewer | Answer requests before treatment, take back an unused approval, review claims, ask questions, decide, and get hints and summaries |
| Insurer: settlement officer | Prepare, authorize, check and reverse simulated payments |
| Insurer: auditor | Read claims, payments, hints and the activity record, without changing anything |
| Insured member | See their own cover, what is left, which clinics asked about them, requests before treatment, cost estimates, claims, decisions and payments, and appeal |
| Verified parent or guardian | The same for a child under 18, until the 18th birthday |
| Platform operator | Check requests for access, create and suspend organizations and see totals, never private records |

### How a claim travels
```mermaid
flowchart LR
  C[Coverage check] -->|plan asks for it| H[Authorization by a reviewer] --> D[Draft and documents]
  C --> D --> S[Submitted] --> R[Under review]
  R -->|question| Q[Clinic answers] --> R
  R -->|small amount| X[Decision]
  R -->|large amount| Z[Second reviewer] --> X
  X -->|appeal| R
  X --> P[Payment prepared] --> A[Second officer authorizes] --> E[Paid, simulated]
```

### Rules the system enforces
- A claim starts only from a recent coverage check. The check answers yes, no or unknown, and never guesses.
- Some services need the insurer's agreement before treatment. An approval sets the benefit aside, belongs to one claim and is not a payment. A claim can use several approvals. Urgent care never waits for it.
- A submitted claim cannot be changed. An answer to a question creates a new version, and old versions stay readable.
- If the insurer would pay more than NGN 250,000 for a claim or a request before treatment, a second reviewer must agree. The insurer's administrator can change this amount.
- A different reviewer decides an appeal, and a new request after a refusal.
- Every payment and every reversal needs two officers. Anyone who reviewed the claim cannot pay it.
- An approval can never exceed the member's yearly limit or a benefit's own limit, even when two reviewers approve at the same moment.
- A pair of glasses is one frame and two lenses, counted over all claims and clinics. Limits can stand inside a larger limit, and a plan renewal cannot start them again by accident.

- Silence never approves. When the insurer is late, both sides see the same clock, and a person decides what to do.
- A cost estimate promises nothing. It uses the same calculation as the claim.
- What a clinic writes down about an outside insurer is its own word. It is never called approved, and never touches a claim, decision or payment.
- Notes about money that arrived are never edited, only taken back with a reason. They change no claim and pay nobody.
- Staff of an insurer never handle a claim of a child they are or were linked to.

## The AI part
| Part | What it does | What it cannot do |
|---|---|---|
| Document reader | Reads printed English bills (PDF, JPG, PNG) in a sealed container and compares them with the claim | Reach the internet, the database or other files |
| Hints: "Worth a closer look" | Clear rules, plus a small learned model whose hints always count as weak | Refuse a claim or accuse anyone |
| Claim summaries | Describe a claim, with a source for every sentence | Decide, advise or add facts |
| Questions about totals | Answer from a fixed list, for example "How many claims are waiting?" | Run free database queries |

**Language models are off by default.** Summaries and questions then come from our own rules, at no cost. When switched on, requests go through OpenRouter to low-cost models chosen by difficulty, with money limits kept in the database. The model never receives names, dates, document text or anything typed by a clinic.

### Measured results, on made-up data only
| Measurement | Result |
|---|---|
| Reading typed bills | 100% of 480 values right |
| Reading scanned bills | 95% right, 5% reported as missing, 0% wrong (240 values) |
| Ranking planted patterns, 1,000 unseen claims (average precision) | Learned model 0.67, clear rules 0.42 |
| The same in a second, different made-up world | Learned model 0.53, clear rules 0.42 |
| Language model summaries | 35 claims in two small live tests, about 1.3 US cents in total |

These results do not show how the system would work on real claims. In the language model tests, no invented facts were found by reading, but the texts told reviewers nothing that the free built-in summary did not. Details: [Phase 07 report](evidence/phase-07/verification-report.md) and [Phase 08 report](evidence/phase-08/verification-report.md).

## How it is built
```mermaid
flowchart LR
  B[Browser] -->|HTTPS 3071| W[Next.js website]
  W -->|8071| A[.NET API and background workers]
  A -->|5433| D[(PostgreSQL)]
  A -->|8073| V[ClamAV virus scanner]
  A -->|8072| O[Sealed Python document reader]
  A -.->|only if switched on| L[OpenRouter]
```

| Part | Technology |
|---|---|
| API | C#, .NET 10, ASP.NET Core, Entity Framework Core; one application with four layers |
| Website | Next.js 16, React 19, TypeScript, Tailwind CSS 4 |
| Database | PostgreSQL 17 with row-level security |
| Document reader | Python 3.13, FastAPI, Tesseract, pypdf, PDFium |
| Learned model | Logistic regression, trained with scikit-learn and stored as plain numbers |
| Assistants | Microsoft Agent Framework (workflows), OpenRouter |
| Tests | xUnit, Node's test runner, Playwright, axe, pytest |
| Security scans | Gitleaks, Semgrep, Trivy, npm audit, .NET package audit |
| Automation | GitHub Actions |

Everything listens on `127.0.0.1` only. Exact versions are in the lock files, and the reasons for each choice are in [ARCHITECTURE-DECISIONS.md](ARCHITECTURE-DECISIONS.md).

## Security
- **Closed by default:** every address needs sign-in unless it is on a short, tested list.
- **Two layers:** the API and the database each check which organization a person belongs to.
- **Duties at a clinic:** medical reasons and documents open only for the insurance desk, in the API and in the database.
- **Requests for access:** give no rights until a person has checked the organization.
- **Sign-in:** invitation only, with two-step codes for everyone except clinic staff who work only at the front desk. They need it too before they can see all benefits of a patient. Signing out or suspending an organization takes effect on the next request.
- **Documents:** recognized by content, scanned for viruses, encrypted, and locked until clean.
- **Records:** decisions, ledger entries and the activity record are added, never edited.
- **Secrets:** stored outside the project. A commit check and scans look for leaks.

The known risks and what is still open are in the [threat register](docs/21-THREAT-REGISTER.md). To report a weakness, see [SECURITY.md](SECURITY.md).

## Run it
**New here? [START-HERE.md](START-HERE.md) explains every step in simple words,** from starting the system to following a claim. The short version:

You need Ubuntu 22.04 (WSL 2 works), .NET SDK 10.0.116, Node.js 24, Docker and Gitleaks. First-time setup of the computer: [docs/22-LOCAL-SETUP.md](docs/22-LOCAL-SETUP.md).

**Once**, from the project folder:
```bash
scripts/setup-local-db.sh       # database, tables, fictional organizations and invitations
scripts/setup-local-https.sh    # local certificate; prints one command to run in Windows PowerShell
(cd frontend && npm ci)         # website packages
```

**Every time**, in two terminals. These commands work from any folder. The first starts the API, the second the website:
```bash
cd ~/projects/ZubeClaim-AI/backend && dotnet run --project src/ZubeClaim.Api
```
```bash
cd ~/projects/ZubeClaim-AI/frontend && npm run dev
```
Then open https://localhost:3071.

**After you get newer code,** run `scripts/setup-local-db.sh` and `(cd frontend && npm ci)` again. The first updates the tables and never deletes data.

**When needed:**
| Command | Without it |
|---|---|
| `scripts/scanner.sh start` | New documents stay locked |
| `scripts/ai-service.sh start` | Documents are not read; everything else works |
| `scripts/assistants.sh on` | Summaries come from our own rules. Switching on can cost money, so it asks first |

**Sign in for the first time:** invitations are text files in `~/.config/zubeclaim-ai/outbox`. `scripts/invitation.sh EMAIL` shows the newest one for a person. Open its link to create that fictional person's account. [START-HERE.md](START-HERE.md#who-can-you-be) lists all of them. If they have expired, run `scripts/setup-local-db.sh` again. For claims with hints, use the invitation for `reviewer@demo-mutual.example`.

## Test it
```bash
scripts/verify.sh                # build and all backend and website tests
scripts/setup-browser-tests.sh   # test browser, first time only
scripts/test-browser.sh          # follows claims in a real browser
scripts/ai-service.sh test       # document reader and training
scripts/test-ai-service.sh       # tries to break out of the sealed container
scripts/install-scanners.sh      # security scanners, first time only
scripts/scan.sh                  # all security scans
```
Run them one after the other, because they share a test database. After EC-02 S6b, 808 tests passed with none failed or skipped: 616 backend, 76 website code, 41 built website, 32 browser and 43 Python. GitHub runs the same checks on every push to `main`.

## Known limits
- No real data, insurer connection, payment service or email service.
- A member who loses password, phone and recovery codes cannot be reset, and a mistyped email could invite the wrong person. Both must be solved before real people use the system.
- The hints and the document reader were tested only on made-up data.
- No outside insurer is connected. A clinic types what it was told, and nobody can prove it.
- Nobody checks a note about money a second time, and a missing amount cannot be written off.
- The rules for partly paid glasses and for sharing out a limit are our own. An insurer must confirm them.
- Response times have not been measured.
- Browser tests use Chromium only, and nobody has tested the pages with a screen reader yet.

## Documents
| File | Content |
|---|---|
| [START-HERE.md](START-HERE.md) | Simple step-by-step guide: start, sign in, try, test, stop, fix |
| [IMPLEMENTATION.md](IMPLEMENTATION.md) | How the project works inside, its full history, mistakes and fixes. Start here to continue the work |
| [PHASE-STATUS.md](PHASE-STATUS.md) | Progress and approvals |
| [ARCHITECTURE-DECISIONS.md](ARCHITECTURE-DECISIONS.md) | 43 decision records; nine more are drafted for Phase 09 |
| [CLAUDE.md](CLAUDE.md), [AGENTS.md](AGENTS.md) | Rules for AI coding assistants |
| [CLAUDE-CODE-PROMPTS.md](CLAUDE-CODE-PROMPTS.md) | One prompt per phase |
| [docs/](docs) | Product, roles, claim rules, security, privacy, testing, roadmap |
| [evidence/](evidence) | A test report and learning notes for each phase from 01 on, and for each part of the eye care upgrade and of EC-02 |

## Licence
No open-source licence has been chosen yet. The code is public to read; for any other use, ask the owner.
