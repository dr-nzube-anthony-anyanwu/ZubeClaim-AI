# ZubeClaim AI™ — Master Blueprint v1.0
Smarter claims. Faster decisions. Better healthcare.
ZubeVision Technologies Ltd | Dr. Anthony Anyanwu
## What works today
Phase 01 is a secure foundation only: a .NET 10 API that refuses anonymous access, health checks, a local PostgreSQL database, a Next.js start page and security checks. **There is no sign-in, claims processing or AI yet.** See PHASE-STATUS.md.

## Run it
First-time setup of the computer: docs/22-LOCAL-SETUP.md. Then, from `~/projects/ZubeClaim-AI` in Ubuntu:
```bash
scripts/setup-local-db.sh                                   # database, random passwords
(cd frontend && npm ci)                                     # frontend packages, first time only
```
In two terminals:
```bash
cd backend && dotnet run --project src/ZubeClaim.Api        # API on http://127.0.0.1:8071
cd frontend && npm run dev                                  # website on http://127.0.0.1:3071
```
Try it:
```bash
curl -i http://127.0.0.1:8071/health/ready                  # 200 healthy, or 503 if the database is stopped
curl -i http://127.0.0.1:8071/api/v1/foundation/protected   # 401, because nobody can sign in yet
```

## Check it
```bash
scripts/verify.sh            # locked build and all tests
scripts/install-scanners.sh  # pinned scanners, first time only
scripts/scan.sh              # security scans
```

## Documents
CLAUDE.md (working rules), IMPLEMENTATION.md (guide), PHASE-STATUS.md (progress), ARCHITECTURE-DECISIONS.md, CLAUDE-CODE-PROMPTS.md (one prompt per phase), SECURITY.md, and numbered specifications in docs/.

## Constraints
Free-first, supported .NET 10, PostgreSQL, Next.js, Python/OCR/ML, OpenRouter, Android MAUI, cybersecurity from day one. Nigeria-first, synthetic data and simulated settlements. No live users or patient data until separate governance and security approval. Any targets in docs are proposed and not achieved.
