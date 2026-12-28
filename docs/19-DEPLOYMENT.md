# Deployment and operations

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Local-first
Check supported .NET 10 OS, backup, free disk, RAM, dotnet --info, node --version, python3 --version, git --version. Use supported Linux environment if needed. Working directory `~/projects/ZubeClaim-AI` in Ubuntu 22.04 on WSL 2 (ADR-010). Start PostgreSQL with scripts/setup-local-db.sh (127.0.0.1:5433), .NET API on 8071 (HTTPS required before sign-in is added in Phase 02), Next.js on 3071, Python internal service on 8072 when introduced; ports configurable. Ports 3071 and 8071 are different origins: from Phase 02 the browser uses only the web origin, which forwards /api to the API (ADR-009). Bind local development to loopback by default. Set DB connection in user-secrets/env, no real secrets in examples. Docker Compose profiles for optional AI/monitoring. 
## Public synthetic portfolio deployment
Vercel personal non-commercial frontend if terms fit, Render container API subject to sleep and ephemeral filesystem, Neon PostgreSQL free quotas, private object storage with approved free allowance (or disable persistent uploads online until secure storage available). Alternative serve static UI with API where compatible. No live data or funds. Verify quotas, cold starts, timeouts and payment methods; do not bypass provider limits. An offline recorded demo is valid if hosting difficult. Deployment is opt-in, not automatic.
## Operations
TLS, exact origins, protected settings, persistent DB/key storage (ASP.NET Data Protection), no seeded shared admin password on public host, invite/demo accounts restricted with quotas/reset; private worker and storage. Health/readiness, structured redacted logs, job monitoring, backup restore rehearsal, rollback image/migration compatibility, incident playbook. Do not expose local machine publicly or share credentials. 
## Sources
https://render.com/docs/free
https://neon.com/docs/introduction/plans
https://vercel.com/legal/terms
https://learn.microsoft.com/en-us/dotnet/core/install/windows
