# Database design

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Tables (logical, migration-owned)
| Table | Core fields and rules |
|---|---|
| organizations | id UUID, type, status, display_name; unique slug |
| users / org_memberships | Identity user; user_id, org_id, role, status; unique membership |
| provider_contracts | provider_id, insurer_id, effective dates, status; scoped access relationship |
| members / enrollments | member_id, insurer_id, plan_version_id, start/end, status; members linked to verified user where applicable |
| plan_versions / benefit_rules / tariffs | insurer_id, plan_id, version, dates, rule JSON validated, service code, currency, amount; immutable published versions |
| eligibility_checks | provider_id, insurer_id, enrollment_id, service_date, outcome, rule_version, expiry |
| claims | id, provider_id, insurer_id, enrollment_id, current_revision_id, state, row_version |
| claim_revisions / claim_lines | claim_id, revision_no, submitted_at, service date, line_code, quantity, decimal amounts, currency; unique (claim_id, revision_no) |
| documents | claim_revision_id, object_key, sha256, mime, size, scan_status, uploader; quarantine |
| claim_events / reviews / decisions | claim_id, revision, actor, reason, timestamps, allowed amount, policy snapshot; append-only |
| benefit_reservations | enrollment, benefit period, claim decision, amount, status; lock/constraint to prevent over-allocation |
| settlements / ledger_entries | decision_id, simulated_reference, idempotency_key, status, currency, signed decimal entries; unique obligation |
| ai_jobs / findings | claim revision, job lease, agent/model/prompt versions, evidence refs, outcome, confidence, cost, redacted error |
| audit_events / outbox / notifications | actor, org, object, action, status, correlation_id, UTC; minimal payload, outbox lease |
## Integrity
Use UUID, timestamptz UTC, numeric(19,2) for amounts and defined quantity scale, ISO currency, nonnegative checks where appropriate. Foreign keys include scope where meaningful; avoid cross-tenant dangling references. Index insurer/status/date, provider/status/date, enrollment/benefit period, idempotency keys and outbox state. Avoid cascade deletion of claim/financial/audit history.
## Authorization and RLS
App uses resource-based policy on every access; parties to a claim have narrowly scoped shared access, member sees own. DB role must not own tables, be superuser or have BYPASSRLS; migrations separate role. Implement RLS as defense in depth with transaction-local validated actor/org context (not persistent pooled connection state); default deny if absent; test connection reuse, unauthorized joins, jobs and exports. Do not rely on global EF filters alone. Cross-party tables have explicit policies, not global tenant bypass. 
## Migration/backup
Version migrations in repo, test from empty and prior schema, no destructive changes without backup and approval. Encrypted backup, restore in separate instance; record RPO/RTO measured. Seed only generated fixtures.
