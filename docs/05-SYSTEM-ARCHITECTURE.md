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
