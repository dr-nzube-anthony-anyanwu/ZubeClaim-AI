# Roles and permissions

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

| Role | Scope | Allowed | Prohibited |
|---|---|---|---|
| Platform owner/operator | Platform metadata | Organizations, operational metrics, account suspension, configuration | Routine patient browsing, arbitrary adjudication |
| Provider admin | Own provider | Staff invitations, provider profile, own aggregate reports | Other provider records |
| Provider clinician/claims clerk | Own provider + active relationship | Eligibility, drafts, documents, submit, respond | Insurer decisions, settlement |
| Clinic duties (EC-02 S4a) | Own clinic | Front desk: cover checks, visits. Insurance desk: also reasons, documents, requests, claims, outside answers. Billing: amounts, decisions, accepting an amount, unpaid claims and bills, notes about money that arrived | Front desk and billing: medical reasons and documents (ADR-040) |
| Insurer admin | Own insurer | Plan versions, network, assignments, enrollments | Other insurer records |
| Claims reviewer | Assigned insurer and claim permission | Review evidence, request info, recommend or approve under policy | Pay own claim; edit submitted evidence |
| Settlement officer | Own insurer, approved claims | Prepare/authorize simulated settlement, reconcile | Alter decision or amount without correction flow |
| Member | Own verified enrollment/person | Coverage, own claim status, appeal | Other member data or staff tools |
| Verified parent or guardian (EC-02 S2b) | One linked child under 18 | The same pages as the member, for the child; appeal | Anything after the 18th birthday or after the insurer ended the link |
| Auditor | Explicitly granted scoped read | Audit events and masked evidence | Mutations, bulk unrestricted export |
| AI service | Per-job capability | Read allowed snapshots, write AI findings only | Claim approval, payment, identity/admin changes |

Authorizations (EC-01c): the clinic's insurance desk asks, answers and cancels; claims reviewers decide, two of them for large amounts; the insurer's administrator chooses which services need one and for how many days it is valid, but does not decide; auditors read; settlement officers and the platform operator see none; the insured person sees their own.

A user can hold memberships in multiple organizations. Set active organization only after server verifies membership. Authorization checks consider membership, permitted role, resource ownership, insurer/provider relationship, action and claim state; URL ids and token claims alone are insufficient. Two-step sign-in is needed by everyone except clinic staff who work only at the front desk. Staff of an insurer never handle claims or requests of their own child (ADR-038). Since EC-01b, clinic staff with two-step sign-in may see all benefits of one confirmed person, and insured members see which clinics asked (ADR-034). Since UX-02, somebody without an account may only ask for access; the platform operator verifies and approves (ADR-032). As built in Phase 06: there is no exceptional platform access at all (ADR-025), and members reach only prepared views (ADR-024). If exceptional access is ever added: auditor and platform exceptional access require purpose, time limit, approval and audit. Never use UI visibility as security. Test every permission with a second provider and second insurer.
