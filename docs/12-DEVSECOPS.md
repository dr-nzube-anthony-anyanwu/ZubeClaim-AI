# DevSecOps

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Pipeline
On PR: restore/build/test .NET, lint/typecheck/test/build Next.js, pytest/ruff for Python as introduced; secret scan Gitleaks, dependency vulnerability scan (dotnet list package --vulnerable --include-transitive or supported equivalent, npm audit, pip-audit), Semgrep, Trivy filesystem/container scan, generate SBOM. Pin third-party workflow actions to reviewed commit SHA; use minimum permissions, no secrets on untrusted PRs. Run Postgres integration tests in isolated ephemeral DB. On release: signed/provenance where available, image digest pin, migration rehearsal, ZAP baseline against authorized staging only, human promotion and rollback plan.
## Local setup
Use .env.example placeholders, ignore .env*, user-secrets for .NET local, external secret store for deployment. Never echo tokens or commit credentials. Rotate exposed key before cleanup. Separate dev/test DB and synthetic demo credentials. Protect main, require review/checks where plan permits, least privileged CI identity.
## Gates
No build/test failures; review high/critical exploitable findings and license changes; don't bypass scanning or use unsafe auto-fix. Report unavailable tools, don't call them passing. Store sanitized evidence under evidence/phase-N/ (no real data). Verify restore and deploy rollback before public deployment. Configuration schema and secure defaults tested.
