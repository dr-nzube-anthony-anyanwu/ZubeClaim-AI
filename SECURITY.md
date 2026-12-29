# Security policy
Portfolio development only; synthetic data, simulated payments. Report suspected vulnerabilities privately to the project owner, not in public issues containing sensitive detail. No testing systems without authorization.
## Release and incident policy
Critical/high exploitable findings block release pending mitigation. For exposed secret revoke/rotate, restrict access, preserve sanitized evidence and investigate. Do not commit raw findings with credentials or personal data. Follow docs/09-SECURITY-ARCHITECTURE.md, docs/10-THREAT-MODEL.md, docs/11-DATA-PRIVACY.md and docs/12-DEVSECOPS.md. For live pilot require separate legal/security reviews, privacy assessments, documented data agreements, backups and response readiness.
## Reporting a weakness
Use GitHub's private vulnerability reporting for this repository if it is offered under **Security**. Otherwise open an issue that says only that you found something and would like a private contact, without any detail. Never include secrets or personal data.
## What is protected, and how
- Overview: README.md, "Security". Known risks and open points: docs/21-THREAT-REGISTER.md.
- Secrets live outside the project. If a key was ever visible, replace it first and clean up afterwards.
- Every push runs the tests and scans on GitHub. Exceptions are in `.trivyignore.yaml`, each with a reason and an expiry date.
