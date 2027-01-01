# Threat model and abuse cases

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Assets: clinical documents, identity, claim decisions, monetary obligations, keys, logs and AI evidence. Trust boundaries: browser/mobile -> API; API -> DB/storage; worker -> ML/inference; CI -> deploy; organization-to-organization.
| Threat | Risk | Mitigation | Required evidence |
|---|---|---|---|
| Credential abuse | High | MFA, throttling, revocation | login and role tests |
| Broken object authorization | Critical | resource policies + RLS | second tenant test matrix |
| Role escalation | Critical | server role assignment and audited invitations | denied self-promotion |
| Duplicate/replayed settlement | Critical | uniqueness/idempotency, state locks, separation | concurrent replay test |
| SQL injection/mass assignment | High | parameterization, DTO validation | malicious input test |
| Malicious PDF | High | quarantine, scanning, sandbox | harmless test fixture rejection |
| Prompt injection | High | no privileged tools, allowlists, validated evidence | synthetic injection corpus |
| Exfiltration via AI or analytics | Critical | minimization, scoped query registry, egress restrictions | tenant and redaction tests |
| Dependency compromise | High | lockfiles, SBOM, scan, protected CI | scan report |
| Log tampering | High | append-only access and independent checkpoint | restricted update test |
| Denial of service/cost | High | rate/size/job caps, timeouts, quotas | load and budget tests |
| Insider misuse | High | least privilege, dual approval, audit, break-glass | separation test |
| Data loss | High | backup and restore, migration gate | restore evidence |
Review STRIDE categories at each new boundary; add owner, residual risk and due date to risk register. Test only owned local/sandbox systems with fake data. Stop deployment on unresolved critical risk.

## As built (after EC-02)
The table above is the starting point. The real list, with a control, a test and the remaining risk for each of 123 threats, is docs/21-THREAT-REGISTER.md. Since the blueprint, these boundaries were added: clinic duties inside one clinic; parent and child; what a clinic typed against what an insurer on ZubeClaim confirmed; and simulated payments against the clinic's own notes about money.
