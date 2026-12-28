# API contracts

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Base /api/v1, JSON, OpenAPI generated, bearer token for native clients or secure same-origin web cookie with antiforgery on mutations. Every operation authenticates and authorizes resource; no client-supplied tenant authority.
| Method/path | Actor | Notes |
|---|---|---|
| POST /auth/login, /auth/logout | user | Rate limit, MFA flow, revocation; use Identity APIs with secure configuration |
| GET /me; POST /me/active-org | user | Membership lookup/verified switch |
| POST /organizations; POST /organizations/{id}/invitations | scoped admin | No arbitrary role elevation |
| POST /plans; POST /plans/{id}/versions; POST /plan-versions/{id}/publish | insurer | Validate effective dates, immutable publish |
| POST /enrollments; POST /contracts | insurer | Scoped provider relationship |
| POST /eligibility/checks | provider | Minimal output, rate limit |
| POST /claims; PATCH /claims/{id}/draft | provider | Idempotency key, expected revision |
| POST /claims/{id}/documents | provider | Stream to quarantine; size/type limits |
| POST /claims/{id}/submit | provider | Immutable revision, 202 if queued |
| GET /claims; GET /claims/{id} | authorized party | Cursor pagination, filters, minimal DTO |
| POST /claims/{id}/assign; POST /claims/{id}/request-info | insurer reviewer | State and role |
| POST /claims/{id}/resubmit | provider | New revision |
| POST /claims/{id}/decisions; POST /claims/{id}/appeals | reviewer/member as appropriate | Human action, reason, version |
| POST /settlements; POST /settlements/{id}/authorize; POST /settlements/{id}/reconcile | settlement roles | Simulation only, distinct actors |
| POST /claims/{id}/ai-jobs; GET /ai-jobs/{id} | permitted reviewer | Async, limits, findings not decisions |
| GET /analytics/summary; POST /analytics/questions | scoped role | Allowlisted metrics, no arbitrary SQL |
| GET /audit/events | authorized auditor | Scoped, redacted and paginated |
Use RFC-style ProblemDetails, 400 invalid, 401 unauthenticated, 403 forbidden or 404 to avoid existence leakage, 409 concurrency/state conflict, 422 business validation (consistent documented choice), 429 rate limited, 503 dependency unavailable. Never leak stack traces. Idempotency key scoped to actor org/operation, hash normalized request; replay same response, reject differing payload. ETag/If-Match or explicit version. 
## Example
POST /claims with member enrollment ID, serviceDate, items (serviceCode, quantity, unitAmount decimal string, currency NGN) and optional eligibilityCheckId. Server resolves provider/insurer, validates and derives totals; returns id, draft version, state. No bank account or identifiable data in sample.
