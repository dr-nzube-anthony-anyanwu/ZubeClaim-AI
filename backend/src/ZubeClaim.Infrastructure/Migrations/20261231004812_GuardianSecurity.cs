using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Verified parents and guardians see one child at a time, until the 18th birthday, and never handle that child's claims as staff (ADR-038).
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261231004812_GuardianSecurity")]
public sealed class GuardianSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.guardian_links ADD CONSTRAINT guardian_links_rules CHECK (child_id <> guardian_id AND relation IN ('Parent', 'LegalGuardian')
          AND proof IN ('BirthCertificate', 'CourtPaper', 'FamilyPlanRecords') AND NOT (relation = 'LegalGuardian' AND proof = 'BirthCertificate') AND (ended_at IS NULL) = (ended_by IS NULL));
        ALTER TABLE app.claim_events ADD CONSTRAINT claim_events_by_guardian CHECK (by_member OR NOT by_guardian);

        ---------------------------------------------------------------- who is a child, and whose
        -- The 18th birthday. Somebody born on 29 February turns 18 on 28 February.
        CREATE FUNCTION app.adult_from(p_born date) RETURNS date LANGUAGE sql IMMUTABLE SET search_path = '' AS $$ SELECT (p_born + interval '18 years')::date $$;
        -- Children the person may see today. The link belongs to the verified person, who must still have that insurance record.
        CREATE FUNCTION app.my_children() RETURNS TABLE (id uuid, name varchar, member_number varchar, insurer varchar, relation varchar, last_day date)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT c.id, c.display_name, c.member_number, o.display_name, l.relation, app.adult_from(c.date_of_birth) - 1
          FROM app.guardian_links l JOIN app.insured_members c ON c.id = l.child_id JOIN app.insured_members g ON g.id = l.guardian_id JOIN app.organizations o ON o.id = l.insurer_id
          WHERE l.ended_at IS NULL AND l.guardian_user_id = app.current_user_id() AND g.user_id = l.guardian_user_id AND app.today() < app.adult_from(c.date_of_birth) $$;
        -- Whose records a request is about: the person's own, or one child if there is a valid link. The setting alone opens nothing.
        CREATE FUNCTION app.viewed_members() RETURNS TABLE (id uuid) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT m.id FROM app.my_members() m WHERE NULLIF(current_setting('app.child_id', true), '') IS NULL
          UNION ALL SELECT k.id FROM app.my_children() k WHERE k.id = NULLIF(current_setting('app.child_id', true), '')::uuid $$;
        -- Staff never decide about themselves or their child. This stays true after the link has ended.
        CREATE FUNCTION app.concerns_me(p_member uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT EXISTS (SELECT FROM app.insured_members m WHERE m.id = p_member AND m.user_id = app.current_user_id())
            OR EXISTS (SELECT FROM app.guardian_links l WHERE l.child_id = p_member AND l.guardian_user_id = app.current_user_id()) $$;

        CREATE FUNCTION app.guard_guardian_link() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE child app.insured_members; guardian app.insured_members;
          BEGIN
            IF TG_OP = 'UPDATE' THEN
              IF OLD.ended_at IS NOT NULL OR NEW.ended_at IS NULL OR NEW.ended_by IS DISTINCT FROM app.current_user_id() THEN
                RAISE EXCEPTION 'A link can only be ended, once' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            SELECT * INTO child FROM app.insured_members m WHERE m.id = NEW.child_id;
            SELECT * INTO guardian FROM app.insured_members m WHERE m.id = NEW.guardian_id FOR SHARE;
            IF (NEW.ended_at IS NULL AND child.insurer_id = NEW.insurer_id AND guardian.insurer_id = NEW.insurer_id AND app.today() < app.adult_from(child.date_of_birth)
                AND app.today() >= app.adult_from(guardian.date_of_birth) AND guardian.user_id = NEW.guardian_user_id AND NEW.guardian_user_id <> app.current_user_id()
                AND child.user_id IS DISTINCT FROM app.current_user_id()
                AND EXISTS (SELECT FROM identity.users u WHERE u.id = NEW.guardian_user_id AND u.two_factor_enabled)) IS NOT TRUE THEN
              RAISE EXCEPTION 'This link is not allowed' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_guardian_link BEFORE INSERT OR UPDATE ON app.guardian_links FOR EACH ROW EXECUTE FUNCTION app.guard_guardian_link();
        -- When the insurer ends a parent's account, the links end too. A new account needs a new check of the proof.
        CREATE FUNCTION app.end_guardian_links() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            WITH ended AS (UPDATE app.guardian_links l SET ended_at = clock_timestamp(), ended_by = app.current_user_id() WHERE l.guardian_id = NEW.id AND l.ended_at IS NULL RETURNING l.child_id)
            INSERT INTO app.audit_events (id, at, actor_id, organization_id, action, subject_id, succeeded, request_id)
              SELECT gen_random_uuid(), clock_timestamp(), app.current_user_id(), NEW.insurer_id, 'member.guardian_ended', e.child_id, true, 'database' FROM ended e;
            RETURN NULL;
          END $$;
        CREATE TRIGGER end_guardian_links AFTER UPDATE OF user_id ON app.insured_members FOR EACH ROW WHEN (OLD.user_id IS NOT NULL AND NEW.user_id IS DISTINCT FROM OLD.user_id)
          EXECUTE FUNCTION app.end_guardian_links();

        ---------------------------------------------------------------- the same pages, about the person or one child
        CREATE OR REPLACE FUNCTION app.my_claims()
         RETURNS TABLE(id uuid, clinic character varying, insurer character varying, plan_name character varying, service_date date, state text, version integer, total numeric, clinic_accepted boolean)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT c.id, clinic.display_name, insurer.display_name, p.name, c.service_date, app.member_state(c.state), c.version,
               (SELECT r.total FROM app.claim_revisions r WHERE r.claim_id = c.id AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1),
               c.accepted_at IS NOT NULL
             FROM app.claims c JOIN app.organizations clinic ON clinic.id = c.provider_id JOIN app.organizations insurer ON insurer.id = c.insurer_id
             JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE c.state NOT IN ('Draft', 'Cancelled') AND c.member_id IN (SELECT x.id FROM app.viewed_members() x) $$;
        CREATE OR REPLACE FUNCTION app.my_cover_checks()
         RETURNS TABLE(clinic character varying, insurer character varying, at timestamp with time zone, all_benefits boolean)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT p.display_name, i.display_name, k.checked_at, k.service_code IS NULL
          FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.organizations p ON p.id = k.provider_id JOIN app.organizations i ON i.id = k.insurer_id
          WHERE e.member_id IN (SELECT x.id FROM app.viewed_members() x) AND k.checked_at > now() - interval '12 months' ORDER BY k.checked_at DESC LIMIT 200 $$;
        CREATE OR REPLACE FUNCTION app.my_coverage()
         RETURNS TABLE(enrollment_id uuid, insurer character varying, member_number character varying, member_name character varying, plan_name character varying, starts_on date, ends_on date, annual_limit numeric, used numeric, held numeric)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT e.id, o.display_name, m.member_number, m.display_name, p.name, e.starts_on, e.ends_on, v.annual_limit,
               -- An amount set aside by a decision without its second approval would give that decision away.
               COALESCE((SELECT sum(r.amount) FROM app.benefit_reservations r
                 WHERE r.member_id = m.id AND r.plan_version_id = v.id AND r.released_at IS NULL AND app.is_effective(r.decision_id)), 0),
               COALESCE((SELECT sum(h.amount) FROM app.active_holds(m.id, NULL, true) h WHERE h.plan_version_id = v.id), 0)
             FROM app.enrollments e JOIN app.insured_members m ON m.id = e.member_id JOIN app.organizations o ON o.id = m.insurer_id
             JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE m.id IN (SELECT x.id FROM app.viewed_members() x) $$;
        CREATE OR REPLACE FUNCTION app.my_services()
         RETURNS TABLE(enrollment_id uuid, description character varying, is_covered boolean, member_percent numeric, waiting_days integer, member_fixed numeric, category character varying, benefit character varying, amount_limit numeric, times integer, every_months integer, exclusions character varying, needs_authorization boolean, counting character varying, money_months integer)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT e.id, s.description, s.is_covered, s.member_percent, s.waiting_days, s.member_fixed, s.category, b.name, b.amount_limit, b.times, b.every_months, b.exclusions, s.needs_authorization, b.counting, b.money_months
             FROM app.enrollments e JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id
             WHERE e.member_id IN (SELECT x.id FROM app.viewed_members() x) $$;
        CREATE OR REPLACE FUNCTION app.my_benefits()
         RETURNS TABLE(enrollment_id uuid, name character varying, amount_limit numeric, amount_left numeric, times integer, every_months integer, units_left integer, free_again_on date, exclusions character varying, counting character varying, money_months integer, is_larger boolean, frames_left integer, lenses_left integer, larger character varying)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT e.id, b.name, b.amount_limit, room.amount_left, b.times, b.every_months, room.units_left,
            -- Used up means that no piece, no part of a pair or no money is left. Then the person learns from which day some of it is free again.
            CASE WHEN 0 = ANY (ARRAY[room.units_left, room.frames_left + room.lenses_left, room.amount_left]) THEN (SELECT min(later.d) FROM (
                SELECT DISTINCT (u.service_date + make_interval(months => m))::date AS d FROM app.benefit_uses u LEFT JOIN app.plan_benefits above ON above.id = u.larger_id
                  CROSS JOIN LATERAL unnest(ARRAY[b.every_months, b.money_months]) m
                  WHERE u.member_id = e.member_id AND u.insurer_id = b.insurer_id AND m IS NOT NULL AND u.released_at IS NULL AND app.is_effective(u.decision_id)
                    AND (u.benefit_code = b.code OR u.benefit_code = ANY(b.continues) OR (b.is_larger AND (above.code = b.code OR above.code = ANY(b.continues))))) later
              WHERE later.d > app.today() AND (SELECT r.units_left IS DISTINCT FROM 0 AND (r.frames_left + r.lenses_left) IS DISTINCT FROM 0 AND r.amount_left IS DISTINCT FROM 0
                FROM app.limit_room(e.member_id, b.id, later.d, NULL, true) r)) END,
            b.exclusions, b.counting, b.money_months, b.is_larger, room.frames_left, room.lenses_left, room.larger
          FROM app.enrollments e JOIN app.plan_benefits b ON b.plan_version_id = e.plan_version_id CROSS JOIN LATERAL app.benefit_room(e.member_id, b.id, app.today(), NULL, true) room
          WHERE e.member_id IN (SELECT x.id FROM app.viewed_members() x) $$;
        CREATE OR REPLACE FUNCTION app.my_authorizations()
         RETURNS TABLE(id uuid, clinic character varying, insurer character varying, treatment_date date, state text, code character varying, valid_until date, note character varying, is_used boolean, requested_at timestamp with time zone)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT a.id, p.display_name, i.display_name, a.treatment_date, CASE a.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE a.state END, a.code, a.valid_until,
            CASE WHEN a.state IN ('Approved', 'PartiallyApproved', 'Refused') THEN (SELECT d.note FROM app.authorization_decisions d WHERE d.authorization_id = a.id ORDER BY d.round DESC LIMIT 1) END,
            EXISTS (SELECT FROM app.claim_authorizations k JOIN app.claims c ON c.id = k.claim_id WHERE k.authorization_id = a.id AND k.ended_at IS NULL AND c.state NOT IN ('Draft', 'Cancelled')), a.created_at
          FROM app.authorizations a JOIN app.organizations p ON p.id = a.provider_id JOIN app.organizations i ON i.id = a.insurer_id
          WHERE a.member_id IN (SELECT x.id FROM app.viewed_members() x) ORDER BY a.created_at DESC LIMIT 200 $$;
        CREATE OR REPLACE FUNCTION app.guard_claim_step()
         RETURNS trigger
         LANGUAGE plpgsql
         SECURITY DEFINER
         SET search_path TO ''
        AS $$
          DECLARE
            side text := CASE WHEN app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') THEN 'Provider'
                              WHEN app.current_staff_role() = 'ClaimsReviewer' THEN 'Reviewer'
                              WHEN app.current_staff_role() = 'SettlementOfficer' THEN 'Payer'
                              WHEN app.current_staff_role() IS NULL AND EXISTS (SELECT FROM app.viewed_members() m WHERE m.id = OLD.member_id) THEN 'Member' ELSE 'None' END;
            me uuid := app.current_user_id();
            ready boolean := true;
          BEGIN
            IF NEW.version <> OLD.version + 1 THEN
              RAISE EXCEPTION 'The claim was changed by someone else' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.accepted_at IS DISTINCT FROM OLD.accepted_at AND NOT (side = 'Provider' AND OLD.accepted_at IS NULL AND OLD.state = 'PartiallyApproved' AND NEW.state = OLD.state)
              AND NOT (side = 'Member' AND NEW.accepted_at IS NULL AND NEW.state = 'AppealPending') THEN
              RAISE EXCEPTION 'This decision cannot be accepted' USING ERRCODE = 'ZC003';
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
        CREATE OR REPLACE FUNCTION app.appeal_my_claim(p_claim uuid, p_version integer, p_reason character varying)
         RETURNS boolean
         LANGUAGE plpgsql
         SECURITY DEFINER
         SET search_path TO ''
        AS $$
          DECLARE c app.claims; for_child boolean := NULLIF(current_setting('app.child_id', true), '') IS NOT NULL;
          BEGIN
            SELECT * INTO c FROM app.claims x WHERE x.id = p_claim AND x.state NOT IN ('Draft', 'Cancelled')
              AND x.member_id IN (SELECT m.id FROM app.viewed_members() m) FOR UPDATE;
            IF NOT FOUND THEN
              RETURN false;
            END IF;
            IF c.version <> p_version OR length(p_reason) NOT BETWEEN 5 AND 1000 THEN
              RAISE EXCEPTION 'The claim changed' USING ERRCODE = 'ZC003';
            END IF;
            UPDATE app.claims x SET state = 'AppealPending', assigned_to = NULL, accepted_at = NULL, version = c.version + 1 WHERE x.id = c.id;
            INSERT INTO app.claim_events (id, claim_id, claim_version, "from", "to", revision, note, actor_id, by_member, by_guardian, at)
              VALUES (gen_random_uuid(), c.id, c.version + 1, c.state, 'AppealPending', c.current_revision, p_reason, app.current_user_id(), true, for_child, clock_timestamp());
            INSERT INTO app.notices (id, organization_id, claim_id, state, created_at)
              SELECT gen_random_uuid(), o, c.id, 'AppealPending', clock_timestamp() FROM unnest(ARRAY[c.insurer_id, c.provider_id]) o;
            INSERT INTO app.audit_events (id, at, actor_id, organization_id, action, subject_id, succeeded, request_id)
              VALUES (gen_random_uuid(), clock_timestamp(), app.current_user_id(), c.insurer_id, CASE WHEN for_child THEN 'claim.appealed_by_guardian' ELSE 'claim.appealed_by_member' END, c.id, true, 'database');
            RETURN true;
          END $$;
        DROP FUNCTION app.my_claim_steps(uuid);
        CREATE FUNCTION app.my_claim_steps(p_claim uuid)
         RETURNS TABLE(step integer, state text, by_me boolean, by_member boolean, by_guardian boolean, at timestamp with time zone)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT x.claim_version, x.shown, x.by_member AND x.actor_id = app.current_user_id(), x.by_member, x.by_guardian, x.at FROM (
               SELECT app.member_state(h."to") AS shown, h.by_member, h.by_guardian, h.actor_id, h.at, h.claim_version, lag(app.member_state(h."to")) OVER (ORDER BY h.claim_version) AS before
               FROM app.claim_events h WHERE h.claim_id = p_claim AND h."to" <> 'Draft') x
             WHERE app.is_my_claim(p_claim) AND x.shown IS DISTINCT FROM x.before $$;

        ---------------------------------------------------------------- nobody handles the claim of their own child
        CREATE OR REPLACE FUNCTION app.may_decide(p_claim uuid)
         RETURNS boolean
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT app.current_staff_role() = 'ClaimsReviewer'
             AND EXISTS (SELECT FROM app.claims c JOIN app.insured_members m ON m.id = c.member_id
               WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() AND NOT app.concerns_me(m.id))
             AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
               WHERE d.claim_id = p_claim AND (d.decided_by = app.current_user_id() OR (k.agreed AND k.by = app.current_user_id()))) $$;
        CREATE OR REPLACE FUNCTION app.may_confirm(p_decision uuid)
         RETURNS boolean
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT app.current_staff_role() = 'ClaimsReviewer' AND EXISTS (
               SELECT FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.insured_members m ON m.id = c.member_id
               WHERE d.id = p_decision AND c.insurer_id = app.current_org_id() AND c.state = 'AwaitingSecondApproval' AND d.needs_second_approval
                 AND d.decided_by <> app.current_user_id() AND NOT app.concerns_me(m.id)
                 AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = c.id)
                 AND NOT EXISTS (SELECT FROM app.claim_decisions e LEFT JOIN app.decision_confirmations k ON k.decision_id = e.id
                   WHERE e.claim_id = c.id AND e.round < d.round AND (NOT e.needs_second_approval OR k.agreed)
                     AND app.current_user_id() IN (e.decided_by, k.by))) $$;
        CREATE OR REPLACE FUNCTION app.may_pay(p_claim uuid)
         RETURNS boolean
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$ SELECT app.current_staff_role() = 'SettlementOfficer'
             AND EXISTS (SELECT FROM app.claims c JOIN app.insured_members m ON m.id = c.member_id
               WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() AND NOT app.concerns_me(m.id))
             AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
               WHERE d.claim_id = p_claim AND app.current_user_id() IN (d.decided_by, k.by)) $$;
        CREATE OR REPLACE FUNCTION app.may_decide_authorization(p_authorization uuid)
         RETURNS boolean
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT app.current_staff_role() = 'ClaimsReviewer' AND EXISTS (SELECT FROM app.authorizations a JOIN app.insured_members m ON m.id = a.member_id
            WHERE a.id = p_authorization AND a.insurer_id = app.current_org_id() AND NOT app.concerns_me(m.id)
              AND NOT EXISTS (SELECT FROM app.authorization_decisions d WHERE d.authorization_id = a.id AND d.decided_by = app.current_user_id())
              AND NOT EXISTS (SELECT FROM app.authorization_decisions d LEFT JOIN app.authorization_confirmations k ON k.decision_id = d.id JOIN app.authorizations before ON before.id = d.authorization_id
                JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id JOIN app.authorization_lines l ON l.id = dl.line_id
                WHERE before.member_id = a.member_id AND before.insurer_id = a.insurer_id AND before.id <> a.id AND dl.allowed = 0 AND d.decided_at > now() - interval '90 days'
                  AND (NOT d.needs_second_approval OR k.agreed) AND app.current_user_id() IN (d.decided_by, k.by)
                  AND l.service_code IN (SELECT mine.service_code FROM app.authorization_lines mine WHERE mine.authorization_id = a.id))) $$;

        ---------------------------------------------------------------- who may do what
        ALTER TABLE app.guardian_links ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.guardian_links TO zubeclaim_app;
        GRANT UPDATE (ended_at, ended_by) ON app.guardian_links TO zubeclaim_app;
        CREATE POLICY read_guardian_links ON app.guardian_links FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()));
        CREATE POLICY add_guardian_links ON app.guardian_links FOR INSERT TO zubeclaim_app WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin())
          AND created_by = (SELECT app.current_user_id()));
        CREATE POLICY end_guardian_links ON app.guardian_links FOR UPDATE TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()));
        REVOKE ALL ON FUNCTION app.adult_from(date), app.my_children(), app.viewed_members(), app.concerns_me(uuid), app.guard_guardian_link(), app.end_guardian_links(), app.my_claim_steps(uuid) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.my_children(), app.my_claim_steps(uuid) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
