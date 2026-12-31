using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Duties of clinic staff and one list of work (ADR-040). Every older rule stays; the duty is one more condition on top.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261231082227_DutySecurity")]
public sealed class DutySecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        -- Nobody loses anything today: everybody who works at a clinic, or was invited before, keeps all three duties until the administrator changes them.
        UPDATE app.staff_memberships SET duties = 7 WHERE role IN ('ProviderAdmin', 'ProviderClerk');
        UPDATE app.invitations SET duties = 7 WHERE role IN ('ProviderAdmin', 'ProviderClerk');
        ALTER TABLE app.staff_memberships ADD CONSTRAINT staff_duties CHECK (CASE WHEN role IN ('ProviderAdmin', 'ProviderClerk') THEN duties BETWEEN 0 AND 7 AND (role = 'ProviderAdmin' OR duties > 0) ELSE duties = 0 END);
        ALTER TABLE app.invitations ADD CONSTRAINT invited_duties CHECK (CASE WHEN role IN ('ProviderAdmin', 'ProviderClerk') THEN duties BETWEEN 0 AND 7 AND (role = 'ProviderAdmin' OR duties > 0) ELSE duties = 0 END);
        ALTER TABLE app.work_tasks ADD CONSTRAINT work_kinds CHECK (kind IN ('Visit', 'Authorization', 'Claim', 'Outside'));

        ---------------------------------------------------------------- one question: may this person, by duty?
        -- 1 is the front desk, 2 the insurance desk, 4 billing. It limits only clinic staff. Everybody else is limited by the older rules, which all stay.
        CREATE FUNCTION app.clinic_may(p_duties int) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT COALESCE((SELECT m.role NOT IN ('ProviderAdmin', 'ProviderClerk') OR (m.duties & p_duties) <> 0 FROM app.staff_memberships m JOIN app.organizations o ON o.id = m.organization_id
            WHERE m.user_id = app.current_user_id() AND m.status = 'Active' AND o.status = 'Active' AND m.organization_id = NULLIF(current_setting('app.org_id', true), '')::uuid), true) $$;
        REVOKE ALL ON FUNCTION app.clinic_may(int) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.clinic_may(int) TO zubeclaim_app;
        CREATE OR REPLACE FUNCTION app.is_clinic_staff() RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT COALESCE(app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk'), false) AND app.clinic_may(2) $$; -- used only for outside insurers, which belong to the insurance desk

        ---------------------------------------------------------------- an extra condition on top of every older rule
        -- Reasons, notes, services and documents: only the insurance desk.
        CREATE POLICY insurance_desk_only ON app.claim_revisions AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.claim_lines AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.claim_events AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.claim_documents AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.claim_decisions AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.claim_decision_lines AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.decision_confirmations AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.claim_authorizations AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.authorizations AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.authorization_lines AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.authorization_decisions AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.authorization_decision_lines AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.authorization_events AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.authorization_confirmations AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.outside_insurers AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.outside_records AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.outside_services AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.outside_files AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.outside_events AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        -- A claim itself holds no reason, only where it stands. Billing may accept an amount.
        CREATE POLICY any_duty_reads ON app.claims AS RESTRICTIVE FOR SELECT TO zubeclaim_app USING ((SELECT app.clinic_may(7)));
        CREATE POLICY insurance_desk_creates ON app.claims AS RESTRICTIVE FOR INSERT TO zubeclaim_app WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY desk_or_billing_changes ON app.claims AS RESTRICTIVE FOR UPDATE TO zubeclaim_app USING ((SELECT app.clinic_may(6))) WITH CHECK ((SELECT app.clinic_may(6)));
        CREATE POLICY desk_or_billing_only ON app.settlements AS RESTRICTIVE FOR SELECT TO zubeclaim_app USING ((SELECT app.clinic_may(6)));
        CREATE POLICY desk_or_billing_only ON app.notices AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(6))) WITH CHECK ((SELECT app.clinic_may(6)));
        CREATE POLICY front_or_insurance_desk ON app.visits AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(3))) WITH CHECK ((SELECT app.clinic_may(3)));
        CREATE POLICY front_or_insurance_desk ON app.visit_lines AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(3))) WITH CHECK ((SELECT app.clinic_may(3)));
        CREATE POLICY front_or_insurance_desk ON app.eligibility_checks AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(3))) WITH CHECK ((SELECT app.clinic_may(3)));

        ---------------------------------------------------------------- functions that answer clinic staff directly
        CREATE OR REPLACE FUNCTION app.authorization_labels()
         RETURNS TABLE(authorization_id uuid, partner character varying, member_number character varying, plan_name character varying)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT a.id, o.display_name, m.member_number, p.name FROM app.authorizations a
             JOIN app.organizations o ON o.id = CASE WHEN a.provider_id = app.current_org_id() THEN a.insurer_id ELSE a.provider_id END
             JOIN app.insured_members m ON m.id = a.member_id JOIN app.enrollments e ON e.id = a.enrollment_id
             JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE app.current_org_id() IN (a.provider_id, a.insurer_id) AND app.clinic_may(2) $$;
        CREATE OR REPLACE FUNCTION app.authorizable_services(p_check uuid)
         RETURNS TABLE(code character varying, description character varying, price numeric, asks_eye boolean)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT s.code, s.description, s.price, s.asks_eye FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
          WHERE k.id = p_check AND k.provider_id = app.current_org_id() AND app.clinic_may(2) AND k.expires_at > now() AND k.service_date BETWEEN e.starts_on AND e.ends_on
            AND app.has_contract_today(k.insurer_id) AND s.needs_authorization $$;
        CREATE OR REPLACE FUNCTION app.claim_eyes_missing(p_claim uuid)
         RETURNS TABLE(code character varying)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT DISTINCT l.service_code FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_revisions r ON r.claim_id = c.id AND r.number = c.current_revision
          JOIN app.claim_lines l ON l.revision_id = r.id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
          WHERE c.id = p_claim AND c.provider_id = app.current_org_id() AND app.clinic_may(2) AND s.asks_eye AND l.eye NOT IN ('Right', 'Left', 'Both') $$;
        CREATE OR REPLACE FUNCTION app.claim_authorized(p_claim uuid)
         RETURNS TABLE(claim_line_id uuid, code character varying, authorization_id uuid, choices integer, line_id uuid, units integer, unit_cap numeric, allowed numeric)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT l.id, s.code, agreed.authorization_id, (SELECT count(*)::int FROM app.line_authorizations(l.id)), agreed.line_id, agreed.units, agreed.unit_cap, agreed.allowed
          FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_revisions r ON r.claim_id = c.id JOIN app.claim_lines l ON l.revision_id = r.id
          JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.needs_authorization AND s.code = l.service_code LEFT JOIN LATERAL app.line_authorization(l.id) agreed ON true
          WHERE c.id = p_claim AND ((c.provider_id = app.current_org_id() AND app.clinic_may(2)) OR (c.insurer_id = app.current_org_id() AND c.state NOT IN ('Draft', 'Cancelled') AND r.submitted_at IS NOT NULL)) $$;
        CREATE OR REPLACE FUNCTION app.claim_labels()
         RETURNS TABLE(claim_id uuid, partner character varying, member_number character varying, plan_name character varying)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT c.id, o.display_name, m.member_number, p.name FROM app.claims c
             JOIN app.organizations o ON o.id = CASE WHEN c.provider_id = app.current_org_id() THEN c.insurer_id ELSE c.provider_id END
             JOIN app.insured_members m ON m.id = c.member_id JOIN app.enrollments e ON e.id = c.enrollment_id
             JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE (c.provider_id = app.current_org_id() AND app.clinic_may(7)) OR (c.insurer_id = app.current_org_id() AND c.state NOT IN ('Draft', 'Cancelled')) $$;
        CREATE OR REPLACE FUNCTION app.claimable_check(p_check uuid)
         RETURNS TABLE(insurer_id uuid, member_id uuid, enrollment_id uuid, service_date date)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT c.insurer_id, e.member_id, e.id, c.service_date FROM app.eligibility_checks c JOIN app.enrollments e ON e.id = c.enrollment_id
             WHERE c.id = p_check AND c.provider_id = app.current_org_id() AND app.clinic_may(3) AND c.expires_at > now() $$;
        CREATE OR REPLACE FUNCTION app.overview_services(p_check uuid)
         RETURNS TABLE(code character varying, description character varying, category character varying, is_covered boolean, price numeric, member_percent numeric, member_fixed numeric, waiting_days integer, benefit_id uuid, benefit character varying, exclusions character varying, units_left integer, amount_left numeric, needs_authorization boolean, part character varying, asks_eye boolean, counting character varying, frames_left integer, lenses_left integer, larger_id uuid, larger character varying, larger_left numeric)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT s.code, s.description, s.category, s.is_covered, s.price, s.member_percent, s.member_fixed, s.waiting_days, b.id, b.name, b.exclusions, room.units_left, room.amount_left, s.needs_authorization, s.part, s.asks_eye, b.counting, room.frames_left, room.lenses_left, room.larger_id, room.larger, room.larger_left
          FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
          LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id LEFT JOIN LATERAL app.benefit_room(e.member_id, b.id, k.service_date, NULL, true) room ON true
          WHERE k.id = p_check AND k.service_code IS NULL AND k.outcome = 'Covered' AND k.provider_id = app.current_org_id() AND app.clinic_may(3) AND k.checked_by = app.current_user_id()
            AND k.expires_at > now() AND app.has_contract_today(k.insurer_id) $$;
        CREATE OR REPLACE FUNCTION app.visit_coverage(p_visit uuid)
         RETURNS TABLE(contract_starts_on date, contract_ends_on date, enrollment_id uuid, enrolled_from date, enrolled_to date, first_enrolled_on date, plan_name character varying, plan_starts_on date, plan_ends_on date, is_covered boolean, price numeric, member_percent numeric, waiting_days integer, member_fixed numeric, benefit_id uuid, units_left integer, amount_left numeric, yearly_limit numeric, yearly_left numeric, needs_authorization boolean, part character varying, frames_left integer, lenses_left integer, larger_id uuid, larger character varying, larger_left numeric)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT f.* FROM app.visits v JOIN app.insured_members m ON m.id = v.member_id CROSS JOIN LATERAL app.coverage_facts(v.insurer_id, m.member_number, m.date_of_birth, v.service_date, NULL) f
          WHERE v.id = p_visit AND v.provider_id = app.current_org_id() AND app.clinic_may(3) AND v.state = 'Open' $$;
        CREATE OR REPLACE FUNCTION app.visit_labels()
         RETURNS TABLE(visit_id uuid, insurer character varying, member_number character varying, plan_name character varying)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT v.id, o.display_name, m.member_number, p.name FROM app.visits v JOIN app.organizations o ON o.id = v.insurer_id JOIN app.insured_members m ON m.id = v.member_id
          JOIN app.enrollments e ON e.id = v.enrollment_id JOIN app.plan_versions pv ON pv.id = e.plan_version_id JOIN app.plans p ON p.id = pv.plan_id WHERE v.provider_id = app.current_org_id() AND app.clinic_may(3) $$;
        CREATE OR REPLACE FUNCTION app.visit_services(p_visit uuid)
         RETURNS TABLE(code character varying, description character varying, category character varying, is_covered boolean, needs_authorization boolean, asks_eye boolean)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT s.code, s.description, s.category, s.is_covered, s.needs_authorization, s.asks_eye FROM app.visits v JOIN app.enrollments e ON e.id = v.enrollment_id
          JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id WHERE v.id = p_visit AND v.provider_id = app.current_org_id() AND app.clinic_may(3) $$;
        CREATE OR REPLACE FUNCTION app.coverage_facts(p_insurer uuid, p_number character varying, p_born date, p_date date, p_code character varying)
         RETURNS TABLE(contract_starts_on date, contract_ends_on date, enrollment_id uuid, enrolled_from date, enrolled_to date, first_enrolled_on date, plan_name character varying, plan_starts_on date, plan_ends_on date, is_covered boolean, price numeric, member_percent numeric, waiting_days integer, member_fixed numeric, benefit_id uuid, units_left integer, amount_left numeric, yearly_limit numeric, yearly_left numeric, needs_authorization boolean, part character varying, frames_left integer, lenses_left integer, larger_id uuid, larger character varying, larger_left numeric)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT c.starts_on, c.ends_on, e.id, e.starts_on, e.ends_on,
            -- Waiting periods count from the start of unbroken enrollment, so a renewal does not restart them.
            (WITH RECURSIVE unbroken AS (
               SELECT e.starts_on AS starts_on
               UNION SELECT earlier.starts_on FROM app.enrollments earlier JOIN unbroken u ON earlier.member_id = m.id AND earlier.ends_on = u.starts_on - 1)
             SELECT min(u.starts_on) FROM unbroken u),
            p.name, v.starts_on, v.ends_on, s.is_covered, s.price, s.member_percent, s.waiting_days,
            s.member_fixed, s.benefit_id, room.units_left, room.amount_left,
            v.annual_limit, app.yearly_left(m.id, v.id, true), s.needs_authorization, s.part, room.frames_left, room.lenses_left, room.larger_id, room.larger, room.larger_left
          FROM app.insured_members m
          LEFT JOIN app.provider_contracts c ON c.insurer_id = m.insurer_id AND c.provider_id = app.current_org_id()
            AND p_date BETWEEN c.starts_on AND COALESCE(c.ends_on, 'infinity')
          LEFT JOIN app.enrollments e ON e.member_id = m.id AND p_date BETWEEN e.starts_on AND e.ends_on
          LEFT JOIN app.plan_versions v ON v.id = e.plan_version_id AND v.status = 'Published'
          LEFT JOIN app.plans p ON p.id = v.plan_id
          LEFT JOIN app.plan_services s ON s.plan_version_id = v.id AND s.code = p_code
          -- A decision that still waits for its second reviewer is a secret, so the clinic's answer does not count it.
          LEFT JOIN LATERAL app.benefit_room(m.id, s.benefit_id, p_date, NULL, true) room ON true
          WHERE app.has_contract_today(p_insurer) AND app.clinic_may(3) AND m.insurer_id = p_insurer AND m.member_number = p_number AND m.date_of_birth = p_born $$;
        CREATE OR REPLACE FUNCTION app.guard_claim_step()
         RETURNS trigger
         LANGUAGE plpgsql
         SECURITY DEFINER
         SET search_path TO ''
        AS $$
          DECLARE
            side text := CASE WHEN app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') THEN CASE WHEN app.clinic_may(2) THEN 'Provider' WHEN app.clinic_may(4) THEN 'Billing' ELSE 'None' END
                              WHEN app.current_staff_role() = 'ClaimsReviewer' THEN 'Reviewer'
                              WHEN app.current_staff_role() = 'SettlementOfficer' THEN 'Payer'
                              WHEN app.current_staff_role() IS NULL AND EXISTS (SELECT FROM app.viewed_members() m WHERE m.id = OLD.member_id) THEN 'Member' ELSE 'None' END;
            me uuid := app.current_user_id();
            ready boolean := true;
          BEGIN
            IF NEW.version <> OLD.version + 1 THEN
              RAISE EXCEPTION 'The claim was changed by someone else' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.accepted_at IS DISTINCT FROM OLD.accepted_at AND NOT (side IN ('Provider', 'Billing') AND OLD.accepted_at IS NULL AND OLD.state = 'PartiallyApproved' AND NEW.state = OLD.state)
              AND NOT (side = 'Member' AND NEW.accepted_at IS NULL AND NEW.state = 'AppealPending') THEN
              RAISE EXCEPTION 'This decision cannot be accepted' USING ERRCODE = 'ZC003';
            END IF;
            IF side = 'Billing' AND (NEW.accepted_at IS NOT DISTINCT FROM OLD.accepted_at OR NEW.current_revision <> OLD.current_revision) THEN
              RAISE EXCEPTION 'Billing can only accept an amount' USING ERRCODE = 'ZC003';
            END IF;
            IF side = 'Payer' AND (NEW.assigned_to IS DISTINCT FROM OLD.assigned_to OR NEW.current_revision <> OLD.current_revision) THEN
              RAISE EXCEPTION 'Payments do not change the review' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.state = OLD.state THEN
              RETURN NEW;
            END IF;
            IF (OLD.state, NEW.state, side) NOT IN (
              ('Draft', 'Submitted', 'Provider'), ('Draft', 'Cancelled', 'Provider'), ('Submitted', 'UnderReview', 'Reviewer'),
              ('UnderReview', 'NeedsInformation', 'Reviewer'), ('NeedsInformation', 'Resubmitted', 'Provider'),
              ('Resubmitted', 'UnderReview', 'Reviewer'), ('UnderReview', 'Approved', 'Reviewer'),
              ('UnderReview', 'PartiallyApproved', 'Reviewer'), ('UnderReview', 'Denied', 'Reviewer'),
              ('PartiallyApproved', 'AppealPending', 'Provider'), ('Denied', 'AppealPending', 'Provider'),
              ('PartiallyApproved', 'AppealPending', 'Member'), ('Denied', 'AppealPending', 'Member'),
              ('AppealPending', 'UnderReview', 'Reviewer'), ('UnderReview', 'AwaitingSecondApproval', 'Reviewer'),
              ('AwaitingSecondApproval', 'Approved', 'Reviewer'), ('AwaitingSecondApproval', 'PartiallyApproved', 'Reviewer'),
              ('AwaitingSecondApproval', 'UnderReview', 'Reviewer'), ('Approved', 'SettlementPending', 'Payer'),
              ('PartiallyApproved', 'SettlementPending', 'Payer'), ('SettlementPending', 'Settled', 'Payer'),
              ('SettlementPending', 'SettlementFailed', 'Payer'), ('SettlementFailed', 'SettlementPending', 'Payer'),
              ('SettlementPending', 'Approved', 'Payer'), ('SettlementPending', 'PartiallyApproved', 'Payer'),
              ('SettlementFailed', 'Approved', 'Payer'), ('SettlementFailed', 'PartiallyApproved', 'Payer'), ('Settled', 'Reversed', 'Payer')) THEN
              RAISE EXCEPTION 'This claim step is not allowed' USING ERRCODE = 'ZC003';
            END IF;

            IF NEW.state IN ('Submitted', 'Resubmitted') THEN
              ready := EXISTS (SELECT FROM app.claim_revisions r WHERE r.claim_id = NEW.id AND r.number = NEW.current_revision AND r.submitted_at IS NOT NULL)
                AND NOT EXISTS (SELECT FROM app.claim_documents d WHERE d.claim_id = NEW.id AND d.scan <> 'Clean');
            ELSIF NEW.state = 'AppealPending' THEN
              ready := side = 'Member' OR OLD.accepted_at IS NULL;
            ELSIF OLD.state = 'UnderReview' AND NEW.state IN ('Approved', 'PartiallyApproved', 'Denied', 'AwaitingSecondApproval') THEN
              ready := EXISTS (SELECT FROM app.claim_decisions d WHERE d.claim_id = NEW.id AND d.decided_by = me
                AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = NEW.id)
                AND CASE WHEN NEW.state = 'AwaitingSecondApproval' THEN d.needs_second_approval ELSE d.outcome = NEW.state AND NOT d.needs_second_approval END);
            ELSIF OLD.state = 'AwaitingSecondApproval' THEN
              ready := EXISTS (SELECT FROM app.claim_decisions d JOIN app.decision_confirmations k ON k.decision_id = d.id
                WHERE d.claim_id = NEW.id AND k.by = me AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = NEW.id)
                  AND CASE WHEN NEW.state = 'UnderReview' THEN NOT k.agreed ELSE k.agreed AND d.outcome = NEW.state END);
            ELSIF OLD.state IN ('Approved', 'PartiallyApproved') AND NEW.state = 'SettlementPending' THEN
              ready := app.is_payable(NEW.id) AND EXISTS (SELECT FROM app.settlements s WHERE s.claim_id = NEW.id AND s.kind = 'Payment' AND s.state = 'Prepared');
            ELSIF NEW.state IN ('Approved', 'PartiallyApproved') THEN
              ready := EXISTS (SELECT FROM app.effective_decision(NEW.id) d WHERE d.outcome = NEW.state)
                AND NOT EXISTS (SELECT FROM app.settlements s WHERE s.claim_id = NEW.id AND s.kind = 'Payment' AND s.state <> 'Cancelled');
            ELSIF NEW.state IN ('SettlementPending', 'SettlementFailed', 'Settled', 'Reversed') THEN
              ready := EXISTS (SELECT FROM app.settlements s WHERE s.claim_id = NEW.id AND s.kind || ' ' || s.state = CASE NEW.state
                WHEN 'SettlementPending' THEN 'Payment Sending' WHEN 'SettlementFailed' THEN 'Payment Failed'
                WHEN 'Settled' THEN 'Payment Paid' ELSE 'Reversal Paid' END);
            END IF;
            IF NOT ready THEN
              RAISE EXCEPTION 'The claim is not ready for this step' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE OR REPLACE FUNCTION app.guard_authorization_step()
         RETURNS trigger
         LANGUAGE plpgsql
         SECURITY DEFINER
         SET search_path TO ''
        AS $$
          DECLARE
            side text := CASE WHEN app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') AND app.clinic_may(2) THEN 'Provider' WHEN app.current_staff_role() = 'ClaimsReviewer' THEN 'Reviewer'
              WHEN app.current_staff_role() = 'InsurerAdmin' THEN 'Admin' ELSE 'None' END;
            me uuid := app.current_user_id(); ready boolean := true; last app.authorization_decisions;
          BEGIN
            IF NEW.version <> OLD.version + 1 THEN
              RAISE EXCEPTION 'The request was changed by someone else' USING ERRCODE = 'ZC003';
            END IF;
            SELECT * INTO last FROM app.authorization_decisions d WHERE d.authorization_id = NEW.id ORDER BY d.round DESC LIMIT 1;
            IF NEW.state = OLD.state THEN
              -- Only taking a request that somebody put back, and putting one back.
              ready := NEW.state = 'UnderReview' AND ((side = 'Reviewer' AND OLD.assigned_to IS NULL AND NEW.assigned_to = me AND app.may_decide_authorization(NEW.id))
                OR (NEW.assigned_to IS NULL AND (side = 'Admin' OR (side = 'Reviewer' AND OLD.assigned_to = me))));
            ELSIF (OLD.state, NEW.state, side) NOT IN (('Requested', 'UnderReview', 'Reviewer'), ('UnderReview', 'NeedsInformation', 'Reviewer'), ('NeedsInformation', 'Requested', 'Provider'),
                ('UnderReview', 'Approved', 'Reviewer'), ('UnderReview', 'PartiallyApproved', 'Reviewer'), ('UnderReview', 'Refused', 'Reviewer'), ('UnderReview', 'AwaitingSecondApproval', 'Reviewer'),
                ('AwaitingSecondApproval', 'Approved', 'Reviewer'), ('AwaitingSecondApproval', 'PartiallyApproved', 'Reviewer'), ('AwaitingSecondApproval', 'UnderReview', 'Reviewer'),
                ('Requested', 'Cancelled', 'Provider'), ('UnderReview', 'Cancelled', 'Provider'), ('NeedsInformation', 'Cancelled', 'Provider'), ('AwaitingSecondApproval', 'Cancelled', 'Provider'),
                ('Approved', 'Cancelled', 'Provider'), ('PartiallyApproved', 'Cancelled', 'Provider')) THEN
              ready := false;
            ELSIF OLD.state = 'Requested' AND NEW.state = 'UnderReview' THEN
              ready := NEW.assigned_to = me AND app.may_decide_authorization(NEW.id);
            ELSIF NEW.state = 'Cancelled' THEN
              ready := NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = NEW.id AND k.ended_at IS NULL);
            ELSIF OLD.state = 'UnderReview' AND NEW.state = 'NeedsInformation' THEN
              ready := OLD.assigned_to = me;
            ELSIF OLD.state = 'UnderReview' THEN
              ready := OLD.assigned_to = me AND last.decided_by = me
                AND CASE WHEN NEW.state = 'AwaitingSecondApproval' THEN last.needs_second_approval ELSE last.outcome = NEW.state AND NOT last.needs_second_approval END;
            ELSIF OLD.state = 'AwaitingSecondApproval' THEN
              ready := EXISTS (SELECT FROM app.authorization_confirmations k WHERE k.decision_id = last.id AND k.by = me
                AND CASE WHEN NEW.state = 'UnderReview' THEN NOT k.agreed ELSE k.agreed AND last.outcome = NEW.state END);
            END IF;
            -- The code and its dates are given once, with the approval, and stay inside the insurer's own rule.
            IF ROW (NEW.code, NEW.valid_from, NEW.valid_until, NEW.held_until) IS DISTINCT FROM ROW (OLD.code, OLD.valid_from, OLD.valid_until, OLD.held_until)
              AND (OLD.code IS NOT NULL OR NEW.state = OLD.state OR NEW.state NOT IN ('Approved', 'PartiallyApproved')
                OR NEW.code !~ '^DEMO-AUTH-[A-HJ-NP-Z2-9]{10}$' OR NEW.valid_until > greatest(app.today() + 1 + app.authorization_days(NEW.insurer_id), NEW.treatment_date)
                OR NEW.held_until > greatest(NEW.valid_until, app.today() + 1) + 14) THEN
              ready := false;
            END IF;
            IF ready IS NOT TRUE THEN
              RAISE EXCEPTION 'The request is not ready for this step' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;

        -- For the front desk: where a request of a visit stands, without its reason, code or notes. A second reviewer stays hidden.
        CREATE FUNCTION app.visit_requests(p_visit uuid) RETURNS TABLE (id uuid, state text, valid_until date, services text[], is_open boolean) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT a.id, CASE a.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE a.state END, a.valid_until, (SELECT array_agg(l.description::text ORDER BY l.position) FROM app.authorization_lines l WHERE l.authorization_id = a.id),
            a.state NOT IN ('Refused', 'Cancelled') AND NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = a.id AND k.ended_at IS NULL)
          FROM app.authorizations a WHERE a.visit_id = p_visit AND a.provider_id = app.current_org_id() AND app.clinic_may(3) ORDER BY a.created_at $$;
        -- For billing: totals and decisions in numbers.
        CREATE FUNCTION app.claim_totals() RETURNS TABLE (claim_id uuid, total numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT DISTINCT ON (c.id) c.id, r.total FROM app.claims c JOIN app.claim_revisions r ON r.claim_id = c.id
          WHERE c.provider_id = app.current_org_id() AND app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') AND app.clinic_may(6) ORDER BY c.id, r.number DESC $$;
        CREATE FUNCTION app.claim_money(p_claim uuid) RETURNS TABLE (number int, outcome text, submitted numeric, allowed numeric, member_pays numeric, insurer_pays numeric, at timestamptz)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT (row_number() OVER (ORDER BY d.round))::int, d.outcome, d.submitted, d.allowed, d.member_pays, d.insurer_pays, COALESCE(k.at, d.decided_at)
          FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
          WHERE d.claim_id = p_claim AND c.provider_id = app.current_org_id() AND app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') AND app.clinic_may(6) AND app.is_effective(d.id) $$;

        ---------------------------------------------------------------- one list of work, and who is on it
        CREATE FUNCTION app.work_duties(p_kind text) RETURNS int LANGUAGE sql IMMUTABLE SET search_path = '' AS $$ SELECT CASE p_kind WHEN 'Visit' THEN 3 WHEN 'Claim' THEN 6 WHEN 'Authorization' THEN 2 WHEN 'Outside' THEN 2 ELSE 0 END $$;
        CREATE FUNCTION app.is_our_work(p_kind text, p_id uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT app.clinic_may(app.work_duties(p_kind)) AND app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') AND CASE p_kind
            WHEN 'Visit' THEN EXISTS (SELECT FROM app.visits v WHERE v.id = p_id AND v.provider_id = app.current_org_id())
            WHEN 'Claim' THEN EXISTS (SELECT FROM app.claims c WHERE c.id = p_id AND c.provider_id = app.current_org_id())
            WHEN 'Authorization' THEN EXISTS (SELECT FROM app.authorizations a WHERE a.id = p_id AND a.provider_id = app.current_org_id())
            WHEN 'Outside' THEN EXISTS (SELECT FROM app.outside_records r WHERE r.id = p_id AND r.provider_id = app.current_org_id()) ELSE false END $$;
        -- Colleagues who may open such work. For passing it on.
        CREATE FUNCTION app.work_colleagues(p_kind text) RETURNS TABLE (id uuid, name varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT u.id, u.display_name FROM app.staff_memberships m JOIN identity.users u ON u.id = m.user_id
          WHERE m.organization_id = app.current_org_id() AND app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') AND app.clinic_may(app.work_duties(p_kind))
            AND m.status = 'Active' AND (m.duties & app.work_duties(p_kind)) <> 0 AND m.user_id <> app.current_user_id() $$;
        -- Where everything stands, for every duty. No reasons, notes, codes, documents, services or amounts. A second reviewer stays hidden.
        CREATE FUNCTION app.work_list() RETURNS TABLE (kind text, id uuid, person text, partner varchar, care_on date, state text, is_used boolean, is_accepted boolean, until date, is_mine_to_check boolean,
            taken_by uuid, taken_by_name varchar, at timestamptz) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          WITH work AS (
            (SELECT 'Visit'::text AS kind, v.id, m.member_number::text AS person, o.display_name AS partner, v.service_date AS care_on, v.state::text AS state, false AS is_used, false AS is_accepted, NULL::date AS until, false AS to_check, v.created_at AS at
              FROM app.visits v JOIN app.insured_members m ON m.id = v.member_id JOIN app.organizations o ON o.id = v.insurer_id
              WHERE v.provider_id = app.current_org_id() AND v.state = 'Open' AND app.clinic_may(3) ORDER BY v.created_at DESC LIMIT 200)
            UNION ALL (SELECT 'Authorization', a.id, m.member_number, o.display_name, a.treatment_date, CASE a.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE a.state END,
              EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = a.id AND k.ended_at IS NULL), false, a.valid_until, false, a.created_at
              FROM app.authorizations a JOIN app.insured_members m ON m.id = a.member_id JOIN app.organizations o ON o.id = a.insurer_id
              WHERE a.provider_id = app.current_org_id() ORDER BY a.created_at DESC LIMIT 200)
            UNION ALL (SELECT 'Claim', c.id, m.member_number, o.display_name, c.service_date, CASE c.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE c.state END, false, c.accepted_at IS NOT NULL, NULL, false, c.created_at
              FROM app.claims c JOIN app.insured_members m ON m.id = c.member_id JOIN app.organizations o ON o.id = c.insurer_id
              WHERE c.provider_id = app.current_org_id() ORDER BY c.created_at DESC LIMIT 200)
            UNION ALL (SELECT 'Outside', r.id, r.patient_number || ', ' || r.initials, i.name, r.service_date, r.state, false, false, r.valid_until,
              r.recorded_by <> app.current_user_id() AND NOT EXISTS (SELECT FROM app.outside_files f WHERE f.record_id = r.id AND f.uploaded_by = app.current_user_id()), r.recorded_at
              FROM app.outside_records r JOIN app.outside_insurers i ON i.id = r.insurer_id
              WHERE r.provider_id = app.current_org_id() AND app.clinic_may(2) ORDER BY r.recorded_at DESC LIMIT 200))
          SELECT w.kind, w.id, w.person, w.partner, w.care_on, w.state, w.is_used, w.is_accepted, w.until, w.to_check, t.taken_by, u.display_name, w.at
          FROM work w LEFT JOIN app.work_tasks t ON t.provider_id = app.current_org_id() AND t.kind = w.kind AND t.subject_id = w.id LEFT JOIN identity.users u ON u.id = t.taken_by
          WHERE app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') AND app.clinic_may(7) $$;
        CREATE FUNCTION app.guard_work_task() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE me uuid := app.current_user_id();
          BEGIN
            IF TG_OP = 'INSERT' THEN
              IF (NEW.taken_by = me AND NEW.provider_id = app.current_org_id() AND app.is_our_work(NEW.kind, NEW.subject_id)) IS NOT TRUE THEN
                RAISE EXCEPTION 'This work cannot be taken' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            IF (OLD.taken_by = me OR app.current_staff_role() = 'ProviderAdmin') IS NOT TRUE THEN
              RAISE EXCEPTION 'A colleague has this' USING ERRCODE = 'ZC003';
            END IF;
            IF TG_OP = 'UPDATE' THEN
              -- The colleague's membership is locked, so nobody loses a duty at the same moment and still gets the work.
              PERFORM FROM app.staff_memberships m WHERE m.user_id = NEW.taken_by AND m.organization_id = NEW.provider_id AND m.status = 'Active' AND (m.duties & app.work_duties(NEW.kind)) <> 0 FOR SHARE;
              IF NOT FOUND THEN
                RAISE EXCEPTION 'This colleague cannot do this work' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            RETURN OLD;
          END $$;
        CREATE TRIGGER guard_work_task BEFORE INSERT OR UPDATE OR DELETE ON app.work_tasks FOR EACH ROW EXECUTE FUNCTION app.guard_work_task();

        ---------------------------------------------------------------- giving and losing duties
        CREATE FUNCTION app.guard_duties() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            -- Suspending somebody must always be possible. Only taking the duty from the last person is refused.
            IF OLD.status = 'Active' AND (OLD.duties & 2) <> 0 AND (NEW.duties & 2) = 0 THEN
              PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(NEW.organization_id::text, 11));
              IF NOT EXISTS (SELECT FROM app.staff_memberships m WHERE m.organization_id = NEW.organization_id AND m.id <> NEW.id AND m.status = 'Active' AND (m.duties & 2) <> 0) THEN
                RAISE EXCEPTION 'Nobody would be left at the insurance desk' USING ERRCODE = 'ZC003';
              END IF;
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_duties BEFORE UPDATE ON app.staff_memberships FOR EACH ROW EXECUTE FUNCTION app.guard_duties();
        -- Work of somebody who left, or lost the duty, is free again.
        CREATE FUNCTION app.free_work() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            DELETE FROM app.work_tasks t WHERE t.provider_id = NEW.organization_id AND t.taken_by = NEW.user_id AND (NEW.status <> 'Active' OR (NEW.duties & app.work_duties(t.kind)) = 0);
            RETURN NULL;
          END $$;
        CREATE TRIGGER free_work AFTER UPDATE ON app.staff_memberships FOR EACH ROW EXECUTE FUNCTION app.free_work();
        -- The administrator's own duties: the only change that people can make to themselves.
        CREATE FUNCTION app.set_my_duties(p_duties int) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            UPDATE app.staff_memberships m SET duties = p_duties WHERE m.user_id = app.current_user_id() AND m.organization_id = app.current_org_id() AND m.role = 'ProviderAdmin' AND m.status = 'Active';
            IF NOT FOUND THEN
              RAISE EXCEPTION 'Only an administrator can do this' USING ERRCODE = 'ZC003';
            END IF;
          END $$;
        DROP POLICY join_by_invitation ON app.staff_memberships;
        CREATE POLICY join_by_invitation ON app.staff_memberships FOR INSERT TO zubeclaim_app WITH CHECK (user_id = (SELECT app.current_user_id()) AND status = 'Active' AND EXISTS (SELECT FROM app.invitations i
          WHERE i.token_hash = (SELECT app.invitation_hash()) AND i.organization_id = staff_memberships.organization_id AND i.role = staff_memberships.role AND i.duties = staff_memberships.duties
            AND i.accepted_at IS NULL AND i.expires_at > now()));

        ---------------------------------------------------------------- the same list of access requests, without repeated work
        CREATE OR REPLACE FUNCTION app.access_request_list()
         RETURNS TABLE(id uuid, type character varying, organization_name character varying, city character varying, contact_name character varying, job_title character varying, email character varying, state character varying, created_at timestamp with time zone, decided_at timestamp with time zone, verification character varying, refusal character varying, similar_name character varying)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          -- Every name is made plain once for the whole list, not again for each request.
          WITH known AS MATERIALIZED (SELECT o.display_name, app.plain_name(o.display_name) AS plain, o.created_at FROM app.organizations o),
            asked AS MATERIALIZED (SELECT r.*, app.plain_name(r.organization_name) AS plain FROM app.access_requests r WHERE app.is_platform_operator() AND (r.state <> 'Waiting' OR r.created_at >= now() - interval '30 days')
              ORDER BY (r.state = 'Waiting') DESC, CASE WHEN r.state = 'Waiting' THEN r.created_at END, r.decided_at DESC LIMIT 150)
          SELECT r.id, r.type, r.organization_name, r.city, r.contact_name, r.job_title, r.email, r.state, r.created_at, r.decided_at, r.verification, r.refusal,
            CASE WHEN r.state = 'Waiting' AND length(r.plain) >= 4 THEN (SELECT k.display_name FROM known k
              WHERE length(k.plain) >= 4 AND (strpos(k.plain, r.plain) > 0 OR strpos(r.plain, k.plain) > 0) ORDER BY k.created_at LIMIT 1) END
          FROM asked r ORDER BY (r.state = 'Waiting') DESC, CASE WHEN r.state = 'Waiting' THEN r.created_at END, r.decided_at DESC $$;

        ---------------------------------------------------------------- who may do what
        GRANT UPDATE (duties) ON app.staff_memberships TO zubeclaim_app;
        ALTER TABLE app.work_tasks ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT, DELETE ON app.work_tasks TO zubeclaim_app;
        GRANT UPDATE (taken_by, taken_at) ON app.work_tasks TO zubeclaim_app;
        CREATE POLICY our_work ON app.work_tasks FOR ALL TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.clinic_may(7))) WITH CHECK (provider_id = (SELECT app.current_org_id()));
        REVOKE ALL ON FUNCTION app.visit_requests(uuid), app.claim_totals(), app.claim_money(uuid), app.work_duties(text), app.is_our_work(text, uuid), app.work_colleagues(text), app.work_list(), app.guard_work_task(),
          app.guard_duties(), app.free_work(), app.set_my_duties(int) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.visit_requests(uuid), app.claim_totals(), app.claim_money(uuid), app.is_our_work(text, uuid), app.work_colleagues(text), app.work_list(), app.set_my_duties(int) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
