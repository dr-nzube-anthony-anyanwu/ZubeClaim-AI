# Approved technology stack

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

| Layer | Choice | Notes |
|---|---|---|
| Backend | .NET 10 LTS/C#, ASP.NET Core, EF Core/Npgsql | Check current patches, compatible provider versions |
| Frontend | Next.js/TypeScript/Tailwind/shadcn/ui | Pin supported Node LTS and lockfiles |
| DB | PostgreSQL, optional pgvector | Native local or container; managed Neon for synthetic demo only |
| Auth | ASP.NET Core Identity | Same-origin web cookie; mobile standard OIDC provider, Authorization Code + PKCE; defer mobile if unresolved |
| AI | Microsoft Agent Framework through adapter, Microsoft.Extensions.AI or equivalent OpenAI-compatible HTTP adapter | Validate exact packages and OpenRouter capabilities, never fabricate SDK APIs |
| ML/OCR | Python, FastAPI, scikit-learn, SHAP, Tesseract, pypdf | Verify licensing and OCR isolation; use Python venv |
| Storage | Local private directory abstraction then S3-compatible if necessary | No public bucket |
| Testing | xUnit, PostgreSQL integration tests, pytest, Playwright | Use local/test DB, never production |
| Security | Gitleaks, Trivy, Semgrep CE, OWASP ZAP, ClamAV | Check latest supported versions/terms |
| Ops | GitHub Actions, Docker Engine/Compose or native, OpenTelemetry | Avoid always-on monitoring stack on 16GB laptop |
| Mobile | .NET MAUI Android-first | macOS build host needed for iOS |
## Cost and licensing policy
Existing Claude Code and OpenRouter account; no mandatory paid SaaS, no Ollama, no paid SMS or real money services. Prefer permissive licenses; review transitive license report and commercial terms (including Docker Desktop if used). Any new paid dependency or credit spend needs owner approval. Pin versions after verification, record in ADR, use lock files. Free tiers can change; see deployment guide. 
## Workstation
`~/projects/ZubeClaim-AI` in Ubuntu 22.04 on WSL 2, on the internal drive (ADR-010). Exact versions are in global.json, backend/Directory.Packages.props, frontend/package.json, infrastructure/compose.yaml and scripts/install-scanners.sh. Keep source and database backup separate. No production credentials or patient data.
## As built (after EC-02; neither it nor the eye care upgrade added packages)
| Area | In use | Not used, although planned above |
|---|---|---|
| Backend | .NET 10, ASP.NET Core, EF Core, Npgsql, ASP.NET Core Identity | OpenTelemetry |
| Website | Next.js 16, React 19, TypeScript 6, Tailwind CSS 4, own small components | shadcn/ui |
| Database | PostgreSQL 17 | pgvector, Neon |
| Reader and learning | Python 3.13, FastAPI, pypdf, PDFium, Tesseract 5.5; scikit-learn for training only | SHAP: the model is simple enough to explain by its own numbers |
| Assistants | Microsoft.Agents.AI.Workflows; our own small OpenRouter client | Microsoft.Extensions.AI |
| Storage | Encrypted private folder | S3-compatible storage |
| Tests | xUnit v3, Node's test runner, Playwright, axe, pytest, ruff | |
| Security | Gitleaks, Semgrep CE, Trivy, npm audit, .NET package audit, ClamAV | OWASP ZAP: planned for Phase 10 |
| Mobile | Nothing yet | .NET MAUI: Phase 09 |
