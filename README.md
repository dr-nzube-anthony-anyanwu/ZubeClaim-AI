# ZubeClaim AI™ — Master Blueprint v1.0
Smarter claims. Faster decisions. Better healthcare.
ZubeVision Technologies Ltd | Dr. Anthony Anyanwu
## What works today
Invitation-only sign-in with two-step codes, strict separation between organizations, insurance plans, coverage checks, and complete claims: drafts, scanned documents, review, questions, decisions, second approval of large amounts, appeals and yearly limits. Approved claims are paid with **pretend money only**, with two officers, a ledger, reversals and a comparison with the payment service. Every role has its own home page and menu; members see their own cover and claims and can appeal; auditors read the activity record. A sealed service reads documents and compares them with the claim, and reviewers get hints about things worth a closer look. Assistants describe a claim with sources and answer questions about totals. **The computer never decides. Language models are switched off by default; without them the summaries come from our own rules.** See PHASE-STATUS.md.

## Run it
First-time setup of the computer: docs/22-LOCAL-SETUP.md. Then, from `~/projects/ZubeClaim-AI` in Ubuntu:
```bash
scripts/setup-local-db.sh       # database, tables, fictional organizations and their invitations
scripts/setup-local-https.sh    # local certificate; prints one command to run in Windows
(cd frontend && npm ci)         # frontend packages, first time only
```
In two terminals:
```bash
cd backend && dotnet run --project src/ZubeClaim.Api        # API on http://127.0.0.1:8071
cd frontend && npm run dev                                  # website on https://localhost:3071
```
To add documents to a claim, also run `scripts/scanner.sh start`. To have them read, run `scripts/ai-service.sh start`. Without it, everything else works and documents wait.

Invitations are text files in `~/.config/zubeclaim-ai/outbox`. Open the link inside one to create that person's account. Run `scripts/setup-local-db.sh` again if they have expired.

## Check it
```bash
scripts/verify.sh            # locked build and all tests
scripts/setup-browser-tests.sh  # test browser, first time only
scripts/test-browser.sh      # follows a claim in a real browser; needs the build above
scripts/test-browser.sh live # real virus scanner and reading service, with pretend bills; start both first
scripts/assistants.sh status # language model: key, on or off, money limits
scripts/ai-service.sh test   # tests of the reading service
scripts/test-ai-service.sh   # tries to break out of the sealed container
scripts/install-scanners.sh  # pinned scanners, first time only
scripts/scan.sh              # security scans
```

## Documents
CLAUDE.md (working rules), IMPLEMENTATION.md (guide), PHASE-STATUS.md (progress), ARCHITECTURE-DECISIONS.md, CLAUDE-CODE-PROMPTS.md (one prompt per phase), SECURITY.md, and numbered specifications in docs/.

## Constraints
Free-first, supported .NET 10, PostgreSQL, Next.js, Python/OCR/ML, OpenRouter, Android MAUI, cybersecurity from day one. Nigeria-first, synthetic data and simulated settlements. No live users or patient data until separate governance and security approval. Any targets in docs are proposed and not achieved.
