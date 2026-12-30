# System architecture

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Logical topology
```mermaid
flowchart TD
 W[Next.js web] --> A[ASP.NET Core API]
 M[MAUI Android] --> A
 A --> D[(PostgreSQL)]
 A --> S[Private object storage]
 A --> Q[Durable jobs/outbox in PostgreSQL]
 Q --> B[.NET background worker]
 B --> P[Python ML/OCR internal service]
 B --> L[OpenRouter adapter]
 B --> D
 A --> O[OpenTelemetry]
 B --> O
```
## Components
Single deployable .NET modular monolith initially; projects Api, Application, Domain, Infrastructure and Tests, feature folders Identity, Organizations, Coverage, Claims, Settlements, Audit, Intelligence, Analytics. Domain avoids transport/ORM dependencies. Application exposes commands and queries, explicit authorization, interfaces; Infrastructure implements EF Core, storage, mail and job dispatch. API contracts are DTOs, never expose raw entities. Separate worker process only when needed. Python service is internal, service-authenticated, accepts minimized job snapshots; no direct unrestricted production database access. Next.js consumes OpenAPI-generated types; mobile same contracts. 
## Data and execution
PostgreSQL source of truth, private objects for binary data. Transactional outbox inserts business event and job in same transaction; worker uses leases, bounded retries, idempotent consumer keys, dead-letter and manual recovery. Do not run long AI calls inside DB transactions. Claim review continues if AI unavailable. Structured logs redacted; correlation IDs propagate across service boundaries.
## Deployment decisions
Local native processes or Docker Compose, private bridge network; loopback ports web 3071, API 8071, Python service 8072, virus scanner 8073 and PostgreSQL 5433 (ADR-014); public API only via TLS reverse proxy. Start no Kubernetes, no broker or separate vector service. pgvector optional at AI stage; avoid embeddings of raw patient data. Use readiness/liveness without exposing config. Architecture changes require ADR with motivation, cost and tests.
## As built (after the eye care upgrade)
The text above is the original blueprint. These points differ or are more exact today:

| Blueprint | Built |
|---|---|
| Separate background worker | Two workers and two hourly clean-ups inside the API program, with their own database account that has no table rights (ADR-028, ADR-029, ADR-032, ADR-035) |
| Durable jobs and outbox | Work lists in PostgreSQL (`claim_checks`, `summary_jobs`) with leases and a limited number of attempts. A database trigger adds document checks when a claim is submitted. There is no general outbox |
| Private object storage | A private, encrypted folder outside the project (ADR-021) |
| Notification email | Notices inside the website; invitations are written to a private local folder |
| OpenTelemetry | Not set up. Private structured logs with a request ID instead |
| Types generated from OpenAPI | Written by hand in `frontend/lib/api-client.ts` |
| TLS reverse proxy | `frontend/server.mjs` (ADR-015) |
| Python service on a network | Sealed container; a second small container is the only way in (ADR-028) |
| pgvector | Not installed; nothing needs it |

A diagram and the path of a request and a claim are in IMPLEMENTATION.md, section 4.
