using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Authorization before treatment (ADR-035). The database itself sets the benefit aside with an approval, counts it everywhere, lets one claim use it
/// and refuses a claim decision that gives more than was agreed.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229213500_AuthorizationSecurity")]
public sealed class AuthorizationSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.plan_services ADD CONSTRAINT plan_services_authorization CHECK (is_covered OR NOT needs_authorization);
        ALTER TABLE app.insurer_settings ADD CONSTRAINT insurer_settings_days CHECK (authorization_days BETWEEN 7 AND 90);
        ALTER TABLE app.authorizations ADD CONSTRAINT authorizations_term CHECK (
          CASE WHEN code IS NULL THEN valid_from IS NULL AND valid_until IS NULL AND held_until IS NULL AND state NOT IN ('Approved', 'PartiallyApproved')
          ELSE valid_from <= valid_until AND valid_until < held_until AND state IN ('Approved', 'PartiallyApproved', 'Cancelled') END);
        ALTER TABLE app.authorization_lines ADD CONSTRAINT authorization_lines_amount CHECK (quantity BETWEEN 1 AND 100 AND unit_price >= 0 AND amount = quantity * unit_price);
        ALTER TABLE app.authorization_decisions ADD CONSTRAINT authorization_decisions_values CHECK (insurer_pays BETWEEN 0 AND allowed
          AND outcome IN ('Approved', 'PartiallyApproved', 'Refused') AND (outcome = 'Refused') = (allowed = 0) AND (outcome = 'Approved' OR note IS NOT NULL));
        ALTER TABLE app.authorization_decision_lines ADD CONSTRAINT authorization_decision_lines_amounts
          CHECK (member_pays >= 0 AND insurer_pays >= 0 AND member_pays + insurer_pays = allowed AND units >= 0 AND unit_cap >= 0 AND allowed <= units * unit_cap);
        ALTER TABLE app.authorization_holds ADD CONSTRAINT authorization_holds_values CHECK (units >= 1 AND amount >= 0 AND (benefit_id IS NULL) = (benefit_code IS NULL));
        -- One message is about a claim or about an authorization.
        ALTER TABLE app.notices ADD CONSTRAINT notices_subject CHECK ((claim_id IS NULL) <> (authorization_id IS NULL)
          AND (claim_id IS NULL) = (state IS NULL) AND (authorization_id IS NULL) = (authorization_state IS NULL));

        ---------------------------------------------------------------- who may do what
        CREATE FUNCTION app.authorization_days(p_insurer uuid) RETURNS int LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT COALESCE((SELECT s.authorization_days FROM app.insurer_settings s WHERE s.insurer_id = p_insurer), 30) $$;
        CREATE FUNCTION app.is_effective_authorization(p_decision uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.authorization_decisions d LEFT JOIN app.authorization_confirmations k ON k.decision_id = d.id
             WHERE d.id = p_decision AND (NOT d.needs_second_approval OR k.agreed)) $$;
        -- Not about oneself, not twice for one request, and not after refusing the same service for the same person in the last 90 days.
        CREATE FUNCTION app.may_decide_authorization(p_authorization uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT app.current_staff_role() = 'ClaimsReviewer' AND EXISTS (SELECT FROM app.authorizations a JOIN app.insured_members m ON m.id = a.member_id
            WHERE a.id = p_authorization AND a.insurer_id = app.current_org_id() AND m.user_id IS DISTINCT FROM app.current_user_id()
              AND NOT EXISTS (SELECT FROM app.authorization_decisions d WHERE d.authorization_id = a.id AND d.decided_by = app.current_user_id())
              AND NOT EXISTS (SELECT FROM app.authorization_decisions d LEFT JOIN app.authorization_confirmations k ON k.decision_id = d.id JOIN app.authorizations before ON before.id = d.authorization_id
                JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id JOIN app.authorization_lines l ON l.id = dl.line_id
                WHERE before.member_id = a.member_id AND before.insurer_id = a.insurer_id AND before.id <> a.id AND dl.allowed = 0 AND d.decided_at > now() - interval '90 days'
                  AND (NOT d.needs_second_approval OR k.agreed) AND app.current_user_id() IN (d.decided_by, k.by)
                  AND l.service_code IN (SELECT mine.service_code FROM app.authorization_lines mine WHERE mine.authorization_id = a.id))) $$;
        CREATE FUNCTION app.may_confirm_authorization(p_decision uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT EXISTS (SELECT FROM app.authorization_decisions d JOIN app.authorizations a ON a.id = d.authorization_id
            WHERE d.id = p_decision AND a.state = 'AwaitingSecondApproval' AND d.needs_second_approval AND app.may_decide_authorization(a.id)
              AND d.round = (SELECT max(x.round) FROM app.authorization_decisions x WHERE x.authorization_id = a.id)) $$;
        -- Services of the person's plan that need an authorization, only after this clinic's own recent, recorded check of that person.
        CREATE FUNCTION app.authorizable_services(p_check uuid) RETURNS TABLE (code varchar, description varchar, price numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, s.description, s.price FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
          WHERE k.id = p_check AND k.provider_id = app.current_org_id() AND k.expires_at > now() AND k.service_date BETWEEN e.starts_on AND e.ends_on
            AND app.has_contract_today(k.insurer_id) AND s.needs_authorization $$;
        CREATE FUNCTION app.authorization_labels() RETURNS TABLE (authorization_id uuid, partner varchar, member_number varchar, plan_name varchar)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT a.id, o.display_name, m.member_number, p.name FROM app.authorizations a
             JOIN app.organizations o ON o.id = CASE WHEN a.provider_id = app.current_org_id() THEN a.insurer_id ELSE a.provider_id END
             JOIN app.insured_members m ON m.id = a.member_id JOIN app.enrollments e ON e.id = a.enrollment_id
             JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE app.current_org_id() IN (a.provider_id, a.insurer_id) $$;

        ---------------------------------------------------------------- what is set aside, and what a claim may use
        -- A hold counts until its time is over. A claim sent in time keeps it, and that claim's decision takes its place, so nothing counts twice.
        -- "Only effective" is the view from outside the insurer: it must not show that a second reviewer is still being asked.
        CREATE FUNCTION app.active_holds(p_member uuid, p_except uuid, p_only_effective boolean) RETURNS TABLE (insurer_id uuid, plan_version_id uuid, benefit_id uuid, benefit_code varchar,
            service_date date, units int, amount numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT h.insurer_id, h.plan_version_id, h.benefit_id, h.benefit_code, h.service_date, h.units, h.amount
          FROM app.authorization_holds h JOIN app.authorizations a ON a.id = h.authorization_id
          WHERE h.member_id = p_member AND h.released_at IS NULL AND (h.held_until IS NULL OR h.held_until >= app.today() OR h.kept_by IS NOT NULL)
            AND (NOT p_only_effective OR a.state IN ('Approved', 'PartiallyApproved'))
            AND NOT EXISTS (SELECT FROM app.claims c WHERE c.id = p_except AND c.authorization_id = h.authorization_id)
            AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
              WHERE d.claim_id = h.kept_by AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = d.claim_id)
                AND CASE WHEN p_only_effective THEN NOT d.needs_second_approval OR COALESCE(k.agreed, false) ELSE COALESCE(k.agreed, true) END) $$;
        -- What was agreed for one service of a claim: same clinic, person and plan, and treated on an authorized day.
        CREATE FUNCTION app.authorized_service(p_claim uuid, p_code varchar) RETURNS TABLE (line_id uuid, units int, unit_cap numeric, allowed numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT l.id, dl.units, dl.unit_cap, dl.allowed FROM app.claims c JOIN app.authorizations a ON a.id = c.authorization_id AND a.provider_id = c.provider_id
            AND a.member_id = c.member_id AND a.enrollment_id = c.enrollment_id AND a.state IN ('Approved', 'PartiallyApproved') AND c.service_date BETWEEN a.valid_from AND a.valid_until
          JOIN app.authorization_decisions d ON d.authorization_id = a.id AND d.round = (SELECT max(x.round) FROM app.authorization_decisions x WHERE x.authorization_id = a.id)
          JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id AND dl.allowed > 0 JOIN app.authorization_lines l ON l.id = dl.line_id AND l.service_code = p_code
          WHERE c.id = p_claim $$;
        -- For the two sides of a claim: which of its services need an authorization, and what was agreed.
        CREATE FUNCTION app.claim_authorized(p_claim uuid) RETURNS TABLE (code varchar, line_id uuid, units int, unit_cap numeric, allowed numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, agreed.line_id, agreed.units, agreed.unit_cap, agreed.allowed FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id
          JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.needs_authorization LEFT JOIN LATERAL app.authorized_service(c.id, s.code) agreed ON true
          WHERE c.id = p_claim AND (c.provider_id = app.current_org_id() OR (c.insurer_id = app.current_org_id() AND c.state NOT IN ('Draft', 'Cancelled')))
            AND s.code IN (SELECT l.service_code FROM app.claim_revisions r JOIN app.claim_lines l ON l.revision_id = r.id WHERE r.claim_id = c.id) $$;
        CREATE FUNCTION app.claim_limit_left(p_claim uuid) RETURNS numeric LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT v.annual_limit - COALESCE((SELECT sum(r.amount) FROM app.benefit_reservations r WHERE r.member_id = c.member_id AND r.plan_version_id = v.id AND r.released_at IS NULL AND r.claim_id <> c.id), 0)
            - COALESCE((SELECT sum(h.amount) FROM app.active_holds(c.member_id, c.id, false) h WHERE h.plan_version_id = v.id), 0)
          FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.plan_versions v ON v.id = e.plan_version_id WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() $$;
        -- For the reviewer of a request: what is left for this person on the day of treatment, and of the whole year.
        CREATE FUNCTION app.authorization_room(p_authorization uuid) RETURNS TABLE (benefit_id uuid, units_left int, amount_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT b.id, room.units_left, room.amount_left FROM app.authorizations a JOIN app.enrollments e ON e.id = a.enrollment_id JOIN app.plan_benefits b ON b.plan_version_id = e.plan_version_id
          CROSS JOIN LATERAL app.benefit_room(a.member_id, b.id, a.treatment_date, NULL, false) room WHERE a.id = p_authorization AND a.insurer_id = app.current_org_id() $$;
        CREATE FUNCTION app.authorization_limit_left(p_authorization uuid) RETURNS numeric LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT app.yearly_left(a.member_id, e.plan_version_id, false) FROM app.authorizations a JOIN app.enrollments e ON e.id = a.enrollment_id
          WHERE a.id = p_authorization AND a.insurer_id = app.current_org_id() $$;

        -- The existing rules now count holds as well.
        CREATE OR REPLACE FUNCTION app.benefit_room(p_member uuid, p_benefit uuid, p_date date, p_except uuid, p_only_effective boolean)
          RETURNS TABLE (units_left int, amount_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          WITH b AS (SELECT * FROM app.plan_benefits x WHERE x.id = p_benefit),
            u AS (SELECT x.benefit_id, x.service_date AS d, x.units, x.amount FROM app.benefit_uses x JOIN b ON x.insurer_id = b.insurer_id AND x.benefit_code = b.code
              WHERE x.member_id = p_member AND x.released_at IS NULL AND x.claim_id IS DISTINCT FROM p_except AND (NOT p_only_effective OR app.is_effective(x.decision_id))
              UNION ALL SELECT h.benefit_id, h.service_date, h.units, h.amount FROM b CROSS JOIN LATERAL app.active_holds(p_member, p_except, p_only_effective) h
                WHERE h.insurer_id = b.insurer_id AND h.benefit_code = b.code),
            periods AS (SELECT p_date AS d UNION SELECT u.d FROM u, b WHERE u.d <= p_date AND (u.d + make_interval(months => b.every_months))::date > p_date)
          SELECT CASE WHEN b.times IS NOT NULL THEN greatest(b.times - COALESCE((SELECT max((SELECT sum(u.units) FROM u
                WHERE u.d >= p.d AND u.d < (p.d + make_interval(months => b.every_months))::date)) FROM periods p), 0), 0)::int END,
            CASE WHEN b.amount_limit IS NOT NULL THEN greatest(b.amount_limit - COALESCE((SELECT sum(u.amount) FROM u WHERE u.benefit_id = b.id), 0), 0) END
          FROM b $$;
        CREATE OR REPLACE FUNCTION app.use_benefit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE f record; room record; v_units int;
          BEGIN
            IF NEW.allowed = 0 THEN
              RETURN NULL;
            END IF;
            SELECT c.id AS claim_id, c.insurer_id, c.member_id, c.service_date, b.id AS benefit_id, b.code, l.quantity, least(l.unit_price, s.price, agreed.unit_cap) AS cap INTO f
              FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_lines l ON l.id = NEW.line_id
              JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code JOIN app.plan_benefits b ON b.id = s.benefit_id
              LEFT JOIN LATERAL app.authorized_service(c.id, l.service_code) agreed ON true
              WHERE d.id = NEW.decision_id;
            IF NOT FOUND THEN
              RETURN NULL; -- a service without a benefit
            END IF;
            -- One decision after the other for the same person, so two cannot both take what is left.
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(f.member_id::text || f.insurer_id::text, 6));
            v_units := CASE WHEN f.cap > 0 THEN ceil(NEW.allowed / f.cap) ELSE f.quantity + 1 END; -- part of a piece uses up a whole one
            SELECT * INTO room FROM app.benefit_room(f.member_id, f.benefit_id, f.service_date, NULL, false);
            IF v_units > f.quantity OR v_units > room.units_left OR NEW.insurer_pays > room.amount_left THEN
              RAISE EXCEPTION 'More than what is left of this benefit' USING ERRCODE = 'ZC006';
            END IF;
            INSERT INTO app.benefit_uses (id, insurer_id, member_id, benefit_id, benefit_code, service_date, units, amount, claim_id, decision_id, decision_line_id, created_at)
              VALUES (gen_random_uuid(), f.insurer_id, f.member_id, f.benefit_id, f.code, f.service_date, v_units, NEW.insurer_pays, f.claim_id, NEW.decision_id, NEW.id, now());
            RETURN NULL;
          END $$;
        CREATE OR REPLACE FUNCTION app.yearly_left(p_member uuid, p_version uuid, p_only_effective boolean) RETURNS numeric LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT greatest(v.annual_limit - COALESCE((SELECT sum(r.amount) FROM app.benefit_reservations r WHERE r.member_id = p_member AND r.plan_version_id = v.id
            AND r.released_at IS NULL AND (NOT p_only_effective OR app.is_effective(r.decision_id))), 0)
            - COALESCE((SELECT sum(h.amount) FROM app.active_holds(p_member, NULL, p_only_effective) h WHERE h.plan_version_id = v.id), 0), 0) FROM app.plan_versions v WHERE v.id = p_version $$;
        CREATE OR REPLACE FUNCTION app.guard_yearly_limit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v_limit numeric; v_used numeric;
          BEGIN
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(NEW.member_id::text || NEW.plan_version_id::text, 4));
            SELECT v.annual_limit INTO v_limit FROM app.plan_versions v WHERE v.id = NEW.plan_version_id;
            SELECT COALESCE(sum(r.amount), 0) INTO v_used FROM app.benefit_reservations r
              WHERE r.member_id = NEW.member_id AND r.plan_version_id = NEW.plan_version_id AND r.released_at IS NULL;
            v_used := v_used + COALESCE((SELECT sum(h.amount) FROM app.active_holds(NEW.member_id, NULL, false) h WHERE h.plan_version_id = NEW.plan_version_id), 0);
            IF v_used + NEW.amount > v_limit THEN
              RAISE EXCEPTION 'The yearly limit would be exceeded' USING ERRCODE = 'ZC002';
            END IF;
            RETURN NEW;
          END $$;
        CREATE OR REPLACE FUNCTION app.hint_claim(p_claim uuid) RETURNS jsonb LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT jsonb_build_object('id', c.id, 'clinic', o.display_name, 'day', c.service_date,
            'expected', COALESCE(sum(CASE WHEN s.is_covered AND (NOT s.needs_authorization OR agreed.line_id IS NOT NULL)
              THEN app.insurer_part(least(least(l.unit_price, s.price, agreed.unit_cap) * l.quantity, agreed.allowed), s.member_percent, s.member_fixed) ELSE 0 END), 0)::text,
            'items', COALESCE(jsonb_agg(jsonb_build_object('code', l.service_code, 'quantity', l.quantity, 'unitPrice', l.unit_price::text, 'planPrice', s.price::text)
              ORDER BY l.position) FILTER (WHERE l.id IS NOT NULL), '[]'))
          FROM app.claims c JOIN app.organizations o ON o.id = c.provider_id JOIN app.enrollments e ON e.id = c.enrollment_id
          JOIN LATERAL (SELECT r.id FROM app.claim_revisions r WHERE r.claim_id = c.id AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1) r ON true
          LEFT JOIN app.claim_lines l ON l.revision_id = r.id
          LEFT JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
          LEFT JOIN LATERAL app.authorized_service(c.id, l.service_code) agreed ON s.needs_authorization
          WHERE c.id = p_claim GROUP BY c.id, o.display_name, c.service_date $$;
        CREATE OR REPLACE FUNCTION app.worker_summary_facts(p_job uuid, p_lease uuid) RETURNS jsonb LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.summary_jobs := app.worker_holds_summary(p_job, p_lease); c app.claims; e app.enrollments; v app.plan_versions; r app.claim_revisions;
          BEGIN
            SELECT * INTO c FROM app.claims x WHERE x.id = k.claim_id;
            SELECT * INTO e FROM app.enrollments x WHERE x.id = c.enrollment_id;
            SELECT * INTO v FROM app.plan_versions x WHERE x.id = e.plan_version_id;
            SELECT * INTO r FROM app.claim_revisions x WHERE x.claim_id = c.id AND x.number = k.revision;
            RETURN jsonb_build_object('claim', app.hint_claim(c.id), 'memberNumber', (SELECT m.member_number FROM app.insured_members m WHERE m.id = c.member_id),
              'version', k.revision, 'daysUntilSubmitted', greatest((r.submitted_at AT TIME ZONE 'Africa/Lagos')::date - c.service_date, 0),
              'secondApprovalAbove', app.second_approval_above(c.insurer_id)::text,
              'limitLeft', (v.annual_limit - COALESCE((SELECT sum(b.amount) FROM app.benefit_reservations b WHERE b.member_id = c.member_id AND b.plan_version_id = v.id
                AND b.released_at IS NULL AND b.claim_id <> c.id), 0)
                - COALESCE((SELECT sum(h.amount) FROM app.active_holds(c.member_id, c.id, false) h WHERE h.plan_version_id = v.id), 0))::text,
              'earlierAllowed', (SELECT d.allowed::text FROM app.claim_decisions d WHERE d.claim_id = c.id AND app.is_effective(d.id) AND c.state IN ('AppealPending', 'UnderReview')
                ORDER BY d.round DESC LIMIT 1),
              'contract', (SELECT jsonb_build_object('from', p.starts_on, 'to', p.ends_on) FROM app.provider_contracts p WHERE p.provider_id = c.provider_id AND p.insurer_id = c.insurer_id
                AND c.service_date BETWEEN p.starts_on AND COALESCE(p.ends_on, 'infinity') LIMIT 1),
              'enrollment', jsonb_build_object('from', e.starts_on, 'to', e.ends_on, 'first', app.first_enrolled_on(e.id), 'planFrom', v.starts_on, 'planTo', v.ends_on),
              'services', COALESCE((SELECT jsonb_agg(jsonb_build_object('code', s.code, 'isCovered', s.is_covered, 'price', s.price::text, 'memberPercent', s.member_percent, 'waitingDays', s.waiting_days,
                  'memberFixed', s.member_fixed::text, 'benefitId', s.benefit_id, 'unitsLeft', room.units_left, 'amountLeft', room.amount_left::text,
                  'authorizationMissing', s.needs_authorization AND agreed.line_id IS NULL, 'authorizedLine', agreed.line_id, 'authorizedUnits', agreed.units,
                  'authorizedCap', agreed.unit_cap::text, 'authorizedAmount', agreed.allowed::text))
                FROM app.plan_services s LEFT JOIN LATERAL app.benefit_room(c.member_id, s.benefit_id, c.service_date, c.id, false) room ON true
                  LEFT JOIN LATERAL app.authorized_service(c.id, s.code) agreed ON s.needs_authorization WHERE s.plan_version_id = v.id AND s.code IN (SELECT l.service_code FROM app.claim_lines l WHERE l.revision_id = r.id)), '[]'),
              'checking', EXISTS (SELECT FROM app.claim_checks h WHERE h.claim_id = c.id AND h.revision = k.revision AND h.state IN ('Waiting', 'Running')),
              'hints', COALESCE((SELECT jsonb_agg(jsonb_build_object('kind', h.kind, 'strength', h.strength, 'answered', EXISTS (SELECT FROM app.hint_reviews a WHERE a.hint_id = h.id))
                ORDER BY h.strength DESC, h.kind) FROM app.claim_hints h WHERE h.claim_id = c.id AND h.revision = k.revision), '[]'),
              'documents', COALESCE((SELECT jsonb_agg(jsonb_build_object('status', g.status, 'values', COALESCE((SELECT jsonb_agg(jsonb_build_object('name', x.name, 'status', x.status, 'value', x.value,
                  'code', x.code, 'quantity', x.quantity) ORDER BY x.position) FROM app.reading_values x WHERE x.document_id = d.id), '[]')) ORDER BY d.uploaded_at)
                FROM app.claim_documents d LEFT JOIN app.document_readings g ON g.document_id = d.id WHERE d.claim_id = c.id), '[]'));
          END $$;
        DROP FUNCTION app.coverage_facts(uuid, varchar, date, date, varchar);
        CREATE FUNCTION app.coverage_facts(p_insurer uuid, p_number varchar, p_born date, p_date date, p_code varchar)
          RETURNS TABLE (contract_starts_on date, contract_ends_on date, enrollment_id uuid, enrolled_from date, enrolled_to date,
            first_enrolled_on date, plan_name varchar, plan_starts_on date, plan_ends_on date,
            is_covered boolean, price numeric, member_percent numeric, waiting_days int,
            member_fixed numeric, benefit_id uuid, units_left int, amount_left numeric, yearly_limit numeric, yearly_left numeric, needs_authorization boolean)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT c.starts_on, c.ends_on, e.id, e.starts_on, e.ends_on,
            -- Waiting periods count from the start of unbroken enrollment, so a renewal does not restart them.
            (WITH RECURSIVE unbroken AS (
               SELECT e.starts_on AS starts_on
               UNION SELECT earlier.starts_on FROM app.enrollments earlier JOIN unbroken u ON earlier.member_id = m.id AND earlier.ends_on = u.starts_on - 1)
             SELECT min(u.starts_on) FROM unbroken u),
            p.name, v.starts_on, v.ends_on, s.is_covered, s.price, s.member_percent, s.waiting_days,
            s.member_fixed, s.benefit_id, room.units_left, room.amount_left,
            v.annual_limit, app.yearly_left(m.id, v.id, true), s.needs_authorization
          FROM app.insured_members m
          LEFT JOIN app.provider_contracts c ON c.insurer_id = m.insurer_id AND c.provider_id = app.current_org_id()
            AND p_date BETWEEN c.starts_on AND COALESCE(c.ends_on, 'infinity')
          LEFT JOIN app.enrollments e ON e.member_id = m.id AND p_date BETWEEN e.starts_on AND e.ends_on
          LEFT JOIN app.plan_versions v ON v.id = e.plan_version_id AND v.status = 'Published'
          LEFT JOIN app.plans p ON p.id = v.plan_id
          LEFT JOIN app.plan_services s ON s.plan_version_id = v.id AND s.code = p_code
          -- A decision that still waits for its second reviewer is a secret, so the clinic's answer does not count it.
          LEFT JOIN LATERAL app.benefit_room(m.id, s.benefit_id, p_date, NULL, true) room ON true
          WHERE app.has_contract_today(p_insurer) AND m.insurer_id = p_insurer AND m.member_number = p_number AND m.date_of_birth = p_born $$;
        DROP FUNCTION app.overview_services(uuid);
        CREATE FUNCTION app.overview_services(p_check uuid) RETURNS TABLE (code varchar, description varchar, category varchar, is_covered boolean, price numeric, member_percent numeric,
            member_fixed numeric, waiting_days int, benefit_id uuid, benefit varchar, exclusions varchar, units_left int, amount_left numeric, needs_authorization boolean)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, s.description, s.category, s.is_covered, s.price, s.member_percent, s.member_fixed, s.waiting_days, b.id, b.name, b.exclusions, room.units_left, room.amount_left, s.needs_authorization
          FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
          LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id LEFT JOIN LATERAL app.benefit_room(e.member_id, b.id, k.service_date, NULL, true) room ON true
          WHERE k.id = p_check AND k.service_code IS NULL AND k.outcome = 'Covered' AND k.provider_id = app.current_org_id() AND k.checked_by = app.current_user_id()
            AND k.expires_at > now() AND app.has_contract_today(k.insurer_id) $$;
        DROP FUNCTION app.my_services();
        CREATE FUNCTION app.my_services() RETURNS TABLE (enrollment_id uuid, description varchar, is_covered boolean, member_percent numeric, waiting_days int, member_fixed numeric,
            category varchar, benefit varchar, amount_limit numeric, times int, every_months int, exclusions varchar, needs_authorization boolean) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT e.id, s.description, s.is_covered, s.member_percent, s.waiting_days, s.member_fixed, s.category, b.name, b.amount_limit, b.times, b.every_months, b.exclusions, s.needs_authorization
             FROM app.enrollments e JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id
             WHERE e.member_id IN (SELECT x.id FROM app.my_members() x) $$;
        DROP FUNCTION app.my_coverage();
        CREATE FUNCTION app.my_coverage() RETURNS TABLE (enrollment_id uuid, insurer varchar, member_number varchar, member_name varchar, plan_name varchar,
            starts_on date, ends_on date, annual_limit numeric, used numeric, held numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT e.id, o.display_name, m.member_number, m.display_name, p.name, e.starts_on, e.ends_on, v.annual_limit,
               -- An amount set aside by a decision without its second approval would give that decision away.
               COALESCE((SELECT sum(r.amount) FROM app.benefit_reservations r
                 WHERE r.member_id = m.id AND r.plan_version_id = v.id AND r.released_at IS NULL AND app.is_effective(r.decision_id)), 0),
               COALESCE((SELECT sum(h.amount) FROM app.active_holds(m.id, NULL, true) h WHERE h.plan_version_id = v.id), 0)
             FROM app.enrollments e JOIN app.insured_members m ON m.id = e.member_id JOIN app.organizations o ON o.id = m.insurer_id
             JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE m.id IN (SELECT x.id FROM app.my_members() x) $$;

        ---------------------------------------------------------------- a request moves only along the allowed steps
        CREATE FUNCTION app.guard_authorization_step() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE
            side text := CASE WHEN app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') THEN 'Provider' WHEN app.current_staff_role() = 'ClaimsReviewer' THEN 'Reviewer'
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
              ready := NOT EXISTS (SELECT FROM app.claims c WHERE c.authorization_id = NEW.id AND c.state <> 'Cancelled');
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
        CREATE TRIGGER guard_step BEFORE UPDATE ON app.authorizations FOR EACH ROW EXECUTE FUNCTION app.guard_authorization_step();

        CREATE FUNCTION app.guard_authorization_line() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NOT EXISTS (SELECT FROM app.authorizations a CROSS JOIN LATERAL app.authorizable_services(a.eligibility_check_id) s
                WHERE a.id = NEW.authorization_id AND a.state = 'Requested' AND a.version = 1 AND s.code = NEW.service_code AND s.description = NEW.description) THEN
              RAISE EXCEPTION 'This service cannot be requested' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_line BEFORE INSERT ON app.authorization_lines FOR EACH ROW EXECUTE FUNCTION app.guard_authorization_line();

        CREATE FUNCTION app.guard_authorization_decision() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NEW.needs_second_approval <> (NEW.insurer_pays > (SELECT app.second_approval_above(a.insurer_id) FROM app.authorizations a WHERE a.id = NEW.authorization_id)) THEN
              RAISE EXCEPTION 'The second approval rule was not applied' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_decision BEFORE INSERT ON app.authorization_decisions FOR EACH ROW EXECUTE FUNCTION app.guard_authorization_decision();

        ---------------------------------------------------------------- the hold is written and ended here, never by our program
        CREATE FUNCTION app.hold_benefit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE f record; room record;
          BEGIN
            SELECT a.id AS authorization_id, a.insurer_id, a.member_id, a.treatment_date, e.plan_version_id, l.quantity, l.unit_price, s.price, s.member_percent, s.member_fixed,
                s.needs_authorization, b.id AS benefit_id, b.code INTO STRICT f
              FROM app.authorization_decisions d JOIN app.authorizations a ON a.id = d.authorization_id JOIN app.enrollments e ON e.id = a.enrollment_id
              JOIN app.authorization_lines l ON l.id = NEW.line_id AND l.authorization_id = a.id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
              LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id WHERE d.id = NEW.decision_id;
            IF NEW.allowed = 0 THEN
              RETURN NULL;
            END IF;
            IF NOT f.needs_authorization OR NEW.unit_cap > least(f.unit_price, f.price) OR NEW.units > f.quantity OR NEW.units <> ceil(NEW.allowed / NEW.unit_cap)
                OR NEW.insurer_pays <> app.insurer_part(NEW.allowed, f.member_percent, f.member_fixed) THEN
              RAISE EXCEPTION 'More than the plan allows' USING ERRCODE = 'ZC003';
            END IF;
            -- The same two locks as for a claim's decision, in the same order, so decisions about one person take turns.
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(f.member_id::text || f.insurer_id::text, 6));
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(f.member_id::text || f.plan_version_id::text, 4));
            SELECT * INTO room FROM app.benefit_room(f.member_id, f.benefit_id, f.treatment_date, NULL, false);
            IF NEW.units > room.units_left OR NEW.insurer_pays > room.amount_left THEN
              RAISE EXCEPTION 'More than what is left of this benefit' USING ERRCODE = 'ZC006';
            END IF;
            IF NEW.insurer_pays > app.yearly_left(f.member_id, f.plan_version_id, false) THEN
              RAISE EXCEPTION 'The yearly limit would be exceeded' USING ERRCODE = 'ZC002';
            END IF;
            INSERT INTO app.authorization_holds (id, authorization_id, decision_line_id, insurer_id, member_id, plan_version_id, benefit_id, benefit_code, service_date, units, amount, created_at)
              VALUES (gen_random_uuid(), f.authorization_id, NEW.id, f.insurer_id, f.member_id, f.plan_version_id, f.benefit_id, f.code, f.treatment_date, NEW.units, NEW.insurer_pays, now());
            RETURN NULL;
          END $$;
        CREATE TRIGGER hold_benefit AFTER INSERT ON app.authorization_decision_lines FOR EACH ROW EXECUTE FUNCTION app.hold_benefit();
        CREATE FUNCTION app.end_hold() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF TG_TABLE_NAME = 'authorization_confirmations' THEN
              UPDATE app.authorization_holds h SET released_at = now() WHERE h.released_at IS NULL
                AND h.authorization_id = (SELECT d.authorization_id FROM app.authorization_decisions d WHERE d.id = (to_jsonb(NEW) ->> 'decision_id')::uuid);
            ELSIF to_jsonb(NEW) ->> 'state' = 'Cancelled' THEN
              UPDATE app.authorization_holds h SET released_at = now() WHERE h.released_at IS NULL AND h.authorization_id = NEW.id;
            ELSE
              UPDATE app.authorization_holds h SET held_until = (to_jsonb(NEW) ->> 'held_until')::date WHERE h.released_at IS NULL AND h.authorization_id = NEW.id;
            END IF;
            RETURN NULL;
          END $$;
        CREATE TRIGGER end_hold AFTER INSERT ON app.authorization_confirmations FOR EACH ROW WHEN (NOT NEW.agreed) EXECUTE FUNCTION app.end_hold();
        CREATE TRIGGER end_hold AFTER UPDATE OF state ON app.authorizations FOR EACH ROW WHEN (NEW.state <> OLD.state AND NEW.state IN ('Cancelled', 'Approved', 'PartiallyApproved')) EXECUTE FUNCTION app.end_hold();
        -- Tidies up once an hour. The rules above look at the date themselves, so nothing depends on it.
        CREATE FUNCTION app.release_lapsed_holds() RETURNS int LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE n int;
          BEGIN
            UPDATE app.authorization_holds h SET released_at = now() WHERE h.released_at IS NULL AND h.kept_by IS NULL AND h.held_until < app.today();
            GET DIAGNOSTICS n = ROW_COUNT;
            RETURN n;
          END $$;

        ---------------------------------------------------------------- the claim that uses it
        CREATE FUNCTION app.guard_authorization_use() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE a app.authorizations;
          BEGIN
            IF TG_OP = 'INSERT' THEN
              IF NEW.authorization_id IS NOT NULL THEN
                RAISE EXCEPTION 'Link an authorization after creating the claim' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            IF NEW.authorization_id IS NOT DISTINCT FROM OLD.authorization_id THEN
              RETURN NEW;
            END IF;
            -- The lock makes "use it" and "cancel it" take turns.
            SELECT * INTO a FROM app.authorizations x WHERE x.id = NEW.authorization_id FOR SHARE;
            IF NEW.provider_id IS DISTINCT FROM app.current_org_id() OR OLD.state NOT IN ('Draft', 'NeedsInformation') OR NEW.state <> OLD.state
                OR (NEW.authorization_id IS NOT NULL AND (a.state IN ('Approved', 'PartiallyApproved') AND NEW.service_date BETWEEN a.valid_from AND a.valid_until
                  AND ROW (a.provider_id, a.insurer_id, a.member_id, a.enrollment_id) = ROW (NEW.provider_id, NEW.insurer_id, NEW.member_id, NEW.enrollment_id)) IS NOT TRUE) THEN
              RAISE EXCEPTION 'This authorization does not fit the claim' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_authorization_use BEFORE INSERT OR UPDATE OF authorization_id ON app.claims FOR EACH ROW EXECUTE FUNCTION app.guard_authorization_use();
        -- A claim that is sent in time keeps the hold until it is decided, however long the insurer needs.
        CREATE FUNCTION app.keep_hold() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NEW.authorization_id IS DISTINCT FROM OLD.authorization_id THEN
              UPDATE app.authorization_holds h SET kept_by = NULL WHERE h.kept_by = NEW.id AND h.released_at IS NULL;
            END IF;
            IF NEW.state <> OLD.state AND NEW.state IN ('Submitted', 'Resubmitted') THEN
              UPDATE app.authorization_holds h SET kept_by = NEW.id WHERE h.authorization_id = NEW.authorization_id AND h.released_at IS NULL AND h.held_until >= app.today();
            END IF;
            RETURN NULL;
          END $$;
        CREATE TRIGGER keep_hold AFTER UPDATE OF state, authorization_id ON app.claims FOR EACH ROW WHEN (OLD.authorization_id IS NOT NULL OR NEW.authorization_id IS NOT NULL) EXECUTE FUNCTION app.keep_hold();
        -- Whoever saves a claim's decision cannot forget the authorization, and cannot give more than was agreed.
        CREATE FUNCTION app.require_authorization() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v_claim uuid; v_code varchar; agreed record; used record;
          BEGIN
            SELECT c.id, l.service_code INTO v_claim, v_code FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id
              JOIN app.claim_lines l ON l.id = NEW.line_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code AND s.needs_authorization
              WHERE d.id = NEW.decision_id;
            IF NOT FOUND OR NEW.allowed = 0 THEN
              RETURN NULL;
            END IF;
            SELECT * INTO agreed FROM app.authorized_service(v_claim, v_code);
            SELECT sum(x.allowed) AS allowed, sum(ceil(x.allowed / NULLIF(least(l.unit_price, agreed.unit_cap), 0))) AS units, bool_and(x.allowed <= l.quantity * least(l.unit_price, agreed.unit_cap)) AS fits INTO used
              FROM app.claim_decision_lines x JOIN app.claim_lines l ON l.id = x.line_id WHERE x.decision_id = NEW.decision_id AND l.service_code = v_code AND x.allowed > 0;
            IF (used.allowed <= agreed.allowed AND used.units <= agreed.units AND used.fits) IS NOT TRUE THEN
              RAISE EXCEPTION 'More than what was authorized' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NULL;
          END $$;
        CREATE TRIGGER require_authorization AFTER INSERT ON app.claim_decision_lines FOR EACH ROW EXECUTE FUNCTION app.require_authorization();

        ---------------------------------------------------------------- who sees what
        ALTER TABLE app.authorizations ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_lines ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_decisions ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_decision_lines ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_confirmations ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_holds ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_events ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.authorizations, app.authorization_lines, app.authorization_decisions, app.authorization_decision_lines, app.authorization_confirmations, app.authorization_events TO zubeclaim_app;
        GRANT SELECT ON app.authorization_holds TO zubeclaim_app;
        GRANT UPDATE (state, assigned_to, version, code, valid_from, valid_until, held_until) ON app.authorizations TO zubeclaim_app;
        GRANT UPDATE (authorization_id) ON app.claims TO zubeclaim_app;
        GRANT UPDATE (authorization_days) ON app.insurer_settings TO zubeclaim_app;

        CREATE POLICY read_authorizations ON app.authorizations FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id())
          OR (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('InsurerAdmin', 'ClaimsReviewer', 'Auditor')));
        CREATE POLICY request_authorizations ON app.authorizations FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id()) AND created_by = (SELECT app.current_user_id())
          AND state = 'Requested' AND version = 1 AND assigned_to IS NULL AND code IS NULL AND treatment_date >= (SELECT app.today()) - 15 AND (late_reason IS NOT NULL OR treatment_date >= (SELECT app.today()) - 1)
          AND EXISTS (SELECT FROM app.claimable_check(eligibility_check_id) k WHERE k.insurer_id = authorizations.insurer_id
            AND k.member_id = authorizations.member_id AND k.enrollment_id = authorizations.enrollment_id AND k.service_date = authorizations.treatment_date));
        CREATE POLICY change_authorizations ON app.authorizations FOR UPDATE TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id())
          OR (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('ClaimsReviewer', 'InsurerAdmin')));

        CREATE POLICY read_authorization_lines ON app.authorization_lines FOR SELECT TO zubeclaim_app USING (authorization_id IN (SELECT a.id FROM app.authorizations a));
        CREATE POLICY add_authorization_lines ON app.authorization_lines FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.authorizations a
          WHERE a.id = authorization_id AND a.provider_id = (SELECT app.current_org_id()) AND a.created_by = (SELECT app.current_user_id())));
        CREATE POLICY read_authorization_decisions ON app.authorization_decisions FOR SELECT TO zubeclaim_app USING (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id
          AND (a.insurer_id = (SELECT app.current_org_id()) OR NOT needs_second_approval OR app.is_effective_authorization(authorization_decisions.id))));
        CREATE POLICY add_authorization_decisions ON app.authorization_decisions FOR INSERT TO zubeclaim_app WITH CHECK (decided_by = (SELECT app.current_user_id())
          AND app.may_decide_authorization(authorization_id)
          AND EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND a.state = 'UnderReview' AND a.assigned_to = (SELECT app.current_user_id())));
        CREATE POLICY read_authorization_decision_lines ON app.authorization_decision_lines FOR SELECT TO zubeclaim_app USING (decision_id IN (SELECT d.id FROM app.authorization_decisions d));
        CREATE POLICY add_authorization_decision_lines ON app.authorization_decision_lines FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.authorization_decisions d
          JOIN app.authorizations a ON a.id = d.authorization_id WHERE d.id = decision_id AND d.decided_by = (SELECT app.current_user_id()) AND a.state = 'UnderReview'));
        CREATE POLICY read_authorization_confirmations ON app.authorization_confirmations FOR SELECT TO zubeclaim_app USING (EXISTS (SELECT FROM app.authorization_decisions d
          JOIN app.authorizations a ON a.id = d.authorization_id WHERE d.id = decision_id AND a.insurer_id = (SELECT app.current_org_id())));
        CREATE POLICY add_authorization_confirmations ON app.authorization_confirmations FOR INSERT TO zubeclaim_app
          WITH CHECK (by = (SELECT app.current_user_id()) AND app.may_confirm_authorization(decision_id));
        CREATE POLICY read_authorization_holds ON app.authorization_holds FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id())
          AND (SELECT app.current_staff_role()) IN ('InsurerAdmin', 'ClaimsReviewer', 'Auditor'));
        CREATE POLICY read_authorization_events ON app.authorization_events FOR SELECT TO zubeclaim_app USING (authorization_id IN (SELECT a.id FROM app.authorizations a));
        CREATE POLICY add_authorization_events ON app.authorization_events FOR INSERT TO zubeclaim_app
          WITH CHECK (actor_id = (SELECT app.current_user_id()) AND authorization_id IN (SELECT a.id FROM app.authorizations a));
        ALTER POLICY add_notices ON app.notices WITH CHECK (EXISTS (SELECT FROM app.claims c WHERE c.id = claim_id AND organization_id IN (c.provider_id, c.insurer_id))
          OR EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND organization_id IN (a.provider_id, a.insurer_id)));

        ALTER TABLE app.audit_events DROP CONSTRAINT audit_detail_settings_only, ADD CONSTRAINT audit_detail_settings_only CHECK (detail IS NULL
          OR action IN ('settings.second_approval_changed', 'settings.authorization_days_changed', 'organization.status_changed')
          OR (action = 'organization.created' AND detail IN ('CalledPublicNumber', 'MetInPerson', 'OfficialRegister', 'KnownPartner'))
          OR (action = 'organization.request_refused' AND detail IN ('CouldNotVerify', 'NotAnEyeCareOrInsuranceOrganization', 'AlreadyHasAccess', 'Incomplete')));

        ---------------------------------------------------------------- the insured person's own view: no staff, no clinic's reason, no open second approval
        CREATE FUNCTION app.my_authorizations() RETURNS TABLE (id uuid, clinic varchar, insurer varchar, treatment_date date, state text, code varchar, valid_until date, note varchar, is_used boolean, requested_at timestamptz)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT a.id, p.display_name, i.display_name, a.treatment_date, CASE a.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE a.state END, a.code, a.valid_until,
            CASE WHEN a.state IN ('Approved', 'PartiallyApproved', 'Refused') THEN (SELECT d.note FROM app.authorization_decisions d WHERE d.authorization_id = a.id ORDER BY d.round DESC LIMIT 1) END,
            EXISTS (SELECT FROM app.claims c WHERE c.authorization_id = a.id AND c.state NOT IN ('Draft', 'Cancelled')), a.created_at
          FROM app.authorizations a JOIN app.organizations p ON p.id = a.provider_id JOIN app.organizations i ON i.id = a.insurer_id
          WHERE a.member_id IN (SELECT x.id FROM app.my_members() x) ORDER BY a.created_at DESC LIMIT 200 $$;
        CREATE FUNCTION app.my_authorization_lines() RETURNS TABLE (authorization_id uuid, description varchar, quantity int, units int, allowed numeric, member_pays numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT l.authorization_id, l.description, l.quantity, dl.units, dl.allowed, dl.member_pays
          FROM app.authorization_lines l JOIN app.my_authorizations() a ON a.id = l.authorization_id
          LEFT JOIN app.authorization_decisions d ON d.authorization_id = a.id AND a.state IN ('Approved', 'PartiallyApproved', 'Refused')
            AND d.round = (SELECT max(x.round) FROM app.authorization_decisions x WHERE x.authorization_id = a.id)
          LEFT JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id AND dl.line_id = l.id ORDER BY l.position $$;

        REVOKE ALL ON FUNCTION app.authorization_days(uuid), app.is_effective_authorization(uuid), app.may_decide_authorization(uuid), app.may_confirm_authorization(uuid), app.authorizable_services(uuid),
          app.authorization_labels(), app.active_holds(uuid, uuid, boolean), app.authorized_service(uuid, varchar), app.claim_authorized(uuid), app.claim_limit_left(uuid), app.authorization_room(uuid),
          app.authorization_limit_left(uuid), app.guard_authorization_step(), app.guard_authorization_line(), app.guard_authorization_decision(), app.hold_benefit(), app.end_hold(), app.release_lapsed_holds(),
          app.guard_authorization_use(), app.keep_hold(), app.require_authorization(), app.my_authorizations(), app.my_authorization_lines(),
          app.coverage_facts(uuid, varchar, date, date, varchar), app.overview_services(uuid), app.my_services(), app.my_coverage() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.authorization_days(uuid), app.is_effective_authorization(uuid), app.may_decide_authorization(uuid), app.may_confirm_authorization(uuid), app.authorizable_services(uuid),
          app.authorization_labels(), app.claim_authorized(uuid), app.claim_limit_left(uuid), app.authorization_room(uuid), app.authorization_limit_left(uuid), app.my_authorizations(), app.my_authorization_lines(),
          app.coverage_facts(uuid, varchar, date, date, varchar), app.overview_services(uuid), app.my_services(), app.my_coverage() TO zubeclaim_app;
        GRANT EXECUTE ON FUNCTION app.release_lapsed_holds() TO zubeclaim_worker;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
