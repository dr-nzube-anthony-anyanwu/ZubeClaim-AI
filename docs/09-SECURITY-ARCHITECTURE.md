# Security architecture

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Mandatory controls before adding business features
Default-deny policies, MFA for privileged roles, verified invitations, lockout/rate limits, secure password hashing via Identity, session expiration/revocation, same-origin secure HttpOnly SameSite cookies with CSRF defense. Mobile OIDC + PKCE and OS secure storage; no password grant/custom JWT issuer. TLS in deployed systems, strict origins, CSP/HSTS when HTTPS, no secrets in client bundle. Server-side validation, parameterized queries, DTO allowlists, object authorization on every action.
## Data protection
Private file storage outside webroot, quarantine uploads; magic bytes, allowlisted formats, size/page limits (initial 10 MiB/50 pages), random keys, scanner unavailable => pending/blocked; sandbox OCR/PDF parsing under resource limits; signed short-lived download or authorization proxy, no public links. Encrypt storage/backups on supported infrastructure, protect keys; don't claim encryption if not implemented. Mask logs; audit reads/exports and state transitions. Audit append-only app role, restricted read; hash-chain/checkpoint external anchoring optional, do not claim tamper-proof.
## Service and AI security
Service identity, private network, allowed egress, timeouts, secret rotation, constrained job scopes; no tools with unrestricted SQL or shell, no approval/settlement tools. Validate findings, treat uploaded content as untrusted, redact/minimize before external requests; fail closed if privacy or budget requirements not met. 
## Delivery gates
Map controls to OWASP ASVS and API Security Top 10; review threat model per phase. Test cross-provider/insurer/member reads/writes and indirect paths (documents, exports, jobs, analytics). Verify with negative tests and scanner reports. Critical/high exploitable findings block release; exceptions require owner review, mitigation and expiration; never silently suppress.
## As built (after EC-02)
- **Not built from the plan above:** sign-in for a mobile app (Phase 09), a secret store and encrypted backups (Phase 10). There is no signed download link; the API checks each download instead.
- **Added since:** requests for access give no rights (ADR-032); a clinic's look at a patient's benefits is recorded before it is answered (ADR-034); an authorization code opens nothing by itself (ADR-035).
- **Added by EC-02:** clinic staff see only what their duty needs, checked in the API and the database (ADR-040); a parent's access ends by itself, and staff stay out of their own child's claims (ADR-038); what a clinic writes down about outside insurers cannot reach decisions or payments (ADR-039, ADR-043); estimates and notes about money give no right and are never read by anything that decides or pays (ADR-041, ADR-043); silence approves nothing (ADR-042).
- What protects against what, and what is still open: docs/21-THREAT-REGISTER.md.
## References
- https://owasp.org/www-project-application-security-verification-standard/
- https://owasp.org/API-Security/
- https://learn.microsoft.com/en-us/aspnet/core/security/authorization/resource-based
