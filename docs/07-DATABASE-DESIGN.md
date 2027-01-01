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
## As built (after the eye care upgrade)
The table at the top is the original plan. These are the real tables:

| Schema | Topic | Tables |
|---|---|---|
| `app` | Organizations and people | organizations, staff_memberships, invitations, access_requests, sign_in_resets, insured_members, member_invitations |
| `app` | Coverage | plans, plan_versions, plan_benefits, plan_services, provider_contracts, enrollments, eligibility_checks |
| `app` | Claims | claims, claim_revisions, claim_lines, claim_documents, claim_events, claim_decisions, claim_decision_lines, decision_confirmations, benefit_reservations, benefit_uses, notices |
| `app` | Authorizations | authorizations, authorization_lines, authorization_decisions, authorization_decision_lines, authorization_confirmations, authorization_events, authorization_holds (written only by triggers), treatment_notes, authorization_files, authorization_withdrawals |
| `app` | Visits | visits, visit_lines (only the clinic), claim_authorizations (which authorization belongs to which claim; an ended link stays as history) |
| `app` | Families | guardian_links (which verified person may see which child; only the insurer's administrator reads and ends them; nothing is deleted) |
| `app` | Cost estimates | quotations, quotation_lines (only the clinic writes; the patient reads the newest of each visit through `my_quotations`; written once) |
| `app` | Money that arrived | received_payments, received_parts (the clinic's own notes, only for Billing; written once, only taken back; no decision, payment or ledger entry points at them) |
| `app` | Outside insurers | outside_insurers, outside_records, outside_services, outside_files, outside_events (only the clinic; no link to claims, decisions, payments or authorizations; the database writes the events) |
| `app` | Money from outside insurers | outside_bills, outside_payments, outside_payment_parts (the clinic's own notes, only for Billing; written once, only taken back; linked only to the clinic and its outside records) |
| `app` | Work | work_tasks (who is on a visit, request, claim or outside answer; one person for each) |
| `app` | Payments | settlements, ledger_entries, reconciliation_runs, insurer_settings |
| `app` | Reading and hints | claim_checks, document_readings, reading_values, reading_corrections, claim_hints, hint_reviews |
| `app` | Assistants | summary_jobs, claim_summaries, model_calls, model_limits |
| `app` | Other | audit_events, migrations |
| `identity` | Accounts | users, user_claims, user_logins, user_tokens, sessions, data_protection_keys |
| `paysim` | The pretend payment company's own books | payments, refusals |

- Every table in `app` except `migrations` has row-level security. `access_requests` has no policy and no grant at all: the API reaches it only through functions (ADR-032). The `identity` tables do not, because an account can belong to several organizations (TR-18).
- `eligibility_checks` without a service code are questions for all benefits (ADR-034).
- `notices` are about a claim or about an authorization, never both. `active_holds` is the one place that says which holds count (ADR-035).
- `plan_benefits` may count pairs, run its money for a number of months, stand below one larger limit, and name earlier codes it continues. `benefit_uses` and `authorization_holds` record frames and lenses. `benefit_room` is the one place that says what is left (ADR-036).
- `line_authorization` is the one place that says which authorization a service of a claim uses (ADR-037).
- `my_members` is the person; `viewed_members` is the person or one linked child; `concerns_me` says whether staff must stay out. Never add children to `my_members` (ADR-038).
- `clinic_may(n)` is the one place that asks for a duty: 1 front desk, 2 insurance desk, 4 billing, added up for "one of these". A new table with reasons or documents of a clinic needs a restrictive policy with `clinic_may(2)` (ADR-040).
- `care_facts` gives everything the calculation needs for one person's plan. Only `quotation_facts` (after a fresh, recorded question) and `claim_facts` (an open claim with a fresh check) may ask it (ADR-041).
- `clinic_money`, `refusal_reasons` and `insurer_answer_times` work out the clinic's sums, because Billing may not read decisions themselves. They hide a decision that waits for its second reviewer (ADR-043).
- `outside_money`, `outside_refusals`, `outside_answer_times`, `outside_bill_notes`, `outside_payment_notes` and `outside_payment_lines` do the same for insurers outside ZubeClaim. They give billing the file number, days and amounts, and no initials, services or names of people at the insurer.
- `answer_clock` is the one place that says how long an insurer has taken. It reads the history and never goes below zero. `answer_clocks` is the same for whoever may see the request (ADR-042).
- Accounts, error codes and how to add a migration: IMPLEMENTATION.md, sections 6 and 7.
- **Not done yet:** automatic, encrypted backups and a practised recovery. They belong to Phase 10. Until then, the database is backed up by hand before each change, and the backup is restored into a scratch database as a test.
