# Testing strategy

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Unit: money rounding, coverage dates, transitions, benefit reservations, rules and risk explanation. Integration: real isolated PostgreSQL migrations, RLS and pooled context, identity, storage quarantine, outbox retry and idempotency. Contract: OpenAPI schema and Python DTO. E2E: provider enrollment check -> submit -> insurer review -> request info -> revised claim -> approved -> dual-control simulated settlement -> member status. Separate denial/appeal, upload failure, AI outage. 
## Hard gate matrix
- Anonymous access rejected; role escalation rejected.
- Provider A cannot read/write/export B's resources including guessed UUIDs, documents and job status; insurer X cannot access Y; member only self.
- Authorized parties see permitted claim fields only; platform admin no default raw patient access.
- Duplicate requests/parallel approvals preserve correct balances and versions.
- Privileged actions require MFA, no self-authorized settlement.
- Scanner unavailable blocks download; prompt-injection fixtures cannot invoke privileged operations.
- No secrets committed, dependency findings triaged.
## Evidence
Use xUnit, pytest and Playwright; integration DB isolated and disposable, never run destructive commands on unknown DB. Record exact command, commit, time, counts, failures and environment under evidence/phase-N/. Track requirements FR/NFR IDs and map tests; do not assert coverage or success without actual runs.
