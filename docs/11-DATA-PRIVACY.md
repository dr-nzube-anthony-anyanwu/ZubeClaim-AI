# Data privacy and pilot governance

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Development uses generated fictional records only. Do not use clinic records, actual NHIA identifiers, real invoices, patient names, contact details or real claims. Avoid sending identifiable medical information to AI even if a free model offers zero data retention. Use synthetic-only fixtures, minimized snapshots and no raw documents in external calls by default.
## What a language model receives
Only when the owner has switched it on: numbered facts with plan codes, amounts, counts and rule results, or the known words of a question about totals. See ADR-029 and `scripts/assistants.sh show`, which prints complete examples without sending them.
## What a clinic can see before care (EC-01b)
For one person, confirmed by member number and birth date, while a contract is active: services, price limits, the person's share, what is left, and exclusions. Never names, dates or places of earlier care. Each question is recorded first. The person sees the clinic's name and the time for 12 months. A legal review must confirm this before real data is used (ADR-034).
## Requests before treatment (EC-01c)
A request holds services, prices and a short reason, which can be medical. The asking clinic and that insurer's reviewers, administrators and auditors can read it. It never appears in notices, logs, the activity record or the insured person's pages, and no language model receives it (ADR-035).
## Requests for access
Organization, city, contact name, job title and work email, readable only by the platform operator. Personal details are deleted after 30 days (ADR-032). A public launch needs a legal privacy notice at the form.
## Production readiness checklist (not legal advice or certification)
Engage Nigerian privacy counsel/DPO to assess Nigeria Data Protection Act 2023 and current NDPC guidance, health data classification, lawful basis and any additional conditions, controller/processor roles, data processing agreements, cross-border transfer assessment, DPIA, data subject rights, retention rules, breach escalation and notification timelines. Determine insurer/NHIA obligations and contracts with appropriate experts before a live pilot. Do not hard-code legal deadlines or assume consent always suffices.
## Controls
Data inventory, purpose and access register, collection minimization, field masking, retention configurable by category and contract, legal hold, reviewed deletion/export workflow, audit actor and result. Backups have expiration and controlled restore. Avoid sensitive info in notification emails, telemetry, URLs, analytics and support tickets. Human decisions and explanations required; members can request correction/review. Incident response: contain, revoke, preserve evidence, assess scope, notify responsible DPO/owner, follow verified legal obligations, remediate and review; do not conceal.
## References to verify before live use
- Nigeria Data Protection Commission: https://ndpc.gov.ng/
- National Health Insurance Authority: https://www.nhia.gov.ng/
- OpenRouter provider privacy: https://www.openrouter.ai/docs/guides/privacy/provider-logging
