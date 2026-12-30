# DevSecOps

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Pipeline
On PR: restore/build/test .NET, lint/typecheck/test/build Next.js, pytest/ruff for Python as introduced; secret scan Gitleaks, dependency vulnerability scan (dotnet list package --vulnerable --include-transitive or supported equivalent, npm audit, pip-audit), Semgrep, Trivy filesystem/container scan, generate SBOM. Pin third-party workflow actions to reviewed commit SHA; use minimum permissions, no secrets on untrusted PRs. Run Postgres integration tests in isolated ephemeral DB. On release: signed/provenance where available, image digest pin, migration rehearsal, ZAP baseline against authorized staging only, human promotion and rollback plan.
## Local setup
Use .env.example placeholders, ignore .env*, user-secrets for .NET local, external secret store for deployment. Never echo tokens or commit credentials. Rotate exposed key before cleanup. Separate dev/test DB and synthetic demo credentials. Protect main, require review/checks where plan permits, least privileged CI identity.
Commands: `scripts/verify.sh` builds and tests from lock files; `scripts/install-scanners.sh` installs pinned scanners; `scripts/scan.sh` runs every scan and fails if one fails or cannot run. The commit check in `scripts/git-hooks` refuses personal emails, private files and secrets.
Updating a scanner: change the version and SHA-256 in `install-scanners.sh`, and for Trivy also verify the release signature with cosign (identity `aquasecurity/trivy` release workflow at that version's tag, issuer `token.actions.githubusercontent.com`). Do not use the Trivy GitHub Action (ADR-012).
## Gates
A .NET or npm package with a high or critical advisory fails the build or scan. Lower severities are reviewed. An exception needs a written reason and an expiry date in `.trivyignore.yaml`, reviewed by the owner.
No build/test failures; review high/critical exploitable findings and license changes; don't bypass scanning or use unsafe auto-fix. Report unavailable tools, don't call them passing. Store sanitized evidence under evidence/phase-N/ (no real data). Verify restore and deploy rollback before public deployment. Configuration schema and secure defaults tested.
## As built (after the eye care upgrade)
- `scripts/scan.sh` runs ten scans: secrets in files and in Git history, .NET packages, npm packages, code (Semgrep, including Python), packages and settings (Trivy), three container images, Python packages through Trivy, and a software bill of materials.
- GitHub runs `.github/workflows/ci.yml` on every push to `main` and on pull requests: build, all automatic tests, browser tests, the reader's seal test and all scans. The live document test runs only locally.
- Not used yet: signed builds, pip-audit (Trivy checks the Python packages) and OWASP ZAP (Phase 10).
