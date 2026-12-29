using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Benefits and their limits (ADR-033). The database itself records each use when a decision is saved, refuses more than what
/// is left, and gives it back when the decision no longer counts. Published plans and past decisions are not touched.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229181617_BenefitSecurity")]
public sealed class BenefitSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.plan_benefits ADD CONSTRAINT plan_benefits_values CHECK ((amount_limit IS NULL OR amount_limit >= 0)
          AND (times IS NULL) = (every_months IS NULL) AND (times IS NULL OR times BETWEEN 1 AND 100) AND (every_months IS NULL OR every_months BETWEEN 1 AND 60));
        ALTER TABLE app.plan_services ADD CONSTRAINT plan_services_share CHECK (member_fixed IS NULL OR (member_fixed >= 0 AND member_percent = 0)),
          ADD CONSTRAINT plan_services_benefit CHECK (benefit_id IS NULL OR is_covered);
        ALTER TABLE app.benefit_uses ADD CONSTRAINT benefit_uses_values CHECK (units >= 1 AND amount >= 0);

        ---------------------------------------------------------------- benefits: like services, final once published
        CREATE TRIGGER keep_published BEFORE INSERT OR UPDATE OR DELETE ON app.plan_benefits FOR EACH ROW EXECUTE FUNCTION app.keep_published_services();
        ALTER TABLE app.plan_benefits ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT, DELETE ON app.plan_benefits TO zubeclaim_app;
        CREATE POLICY read_benefits ON app.plan_benefits FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()));
        CREATE POLICY add_benefits ON app.plan_benefits FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin())
            AND EXISTS (SELECT FROM app.plan_versions v WHERE v.id = plan_version_id AND v.insurer_id = plan_benefits.insurer_id));
        CREATE POLICY remove_benefits ON app.plan_benefits FOR DELETE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()));

        ---------------------------------------------------------------- uses: written only by the triggers below
        ALTER TABLE app.benefit_uses ENABLE ROW LEVEL SECURITY;
        GRANT SELECT ON app.benefit_uses TO zubeclaim_app;
        CREATE POLICY read_uses ON app.benefit_uses FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id())
          AND (SELECT app.current_staff_role()) IN ('InsurerAdmin', 'ClaimsReviewer', 'Auditor'));

        -- What is left of a benefit for one person on one date. "2 pieces in 24 months" must hold for every 24 months that include the date,
        -- whether the other uses came before or after it. The fullest such period begins on this date or on the date of a use.
        CREATE FUNCTION app.benefit_room(p_member uuid, p_benefit uuid, p_date date, p_except uuid, p_only_effective boolean)
          RETURNS TABLE (units_left int, amount_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          WITH b AS (SELECT * FROM app.plan_benefits x WHERE x.id = p_benefit),
            u AS (SELECT x.benefit_id, x.service_date AS d, x.units, x.amount FROM app.benefit_uses x JOIN b ON x.insurer_id = b.insurer_id AND x.benefit_code = b.code
              WHERE x.member_id = p_member AND x.released_at IS NULL AND x.claim_id IS DISTINCT FROM p_except AND (NOT p_only_effective OR app.is_effective(x.decision_id))),
            periods AS (SELECT p_date AS d UNION SELECT u.d FROM u, b WHERE u.d <= p_date AND (u.d + make_interval(months => b.every_months))::date > p_date)
          SELECT CASE WHEN b.times IS NOT NULL THEN greatest(b.times - COALESCE((SELECT max((SELECT sum(u.units) FROM u
                WHERE u.d >= p.d AND u.d < (p.d + make_interval(months => b.every_months))::date)) FROM periods p), 0), 0)::int END,
            CASE WHEN b.amount_limit IS NOT NULL THEN greatest(b.amount_limit - COALESCE((SELECT sum(u.amount) FROM u WHERE u.benefit_id = b.id), 0), 0) END
          FROM b $$;

        -- For the insurer's own staff: every benefit of the claim's plan, before this claim itself.
        CREATE FUNCTION app.claim_benefits(p_claim uuid) RETURNS TABLE (benefit_id uuid, units_left int, amount_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT b.id, room.units_left, room.amount_left FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.plan_benefits b ON b.plan_version_id = e.plan_version_id
          CROSS JOIN LATERAL app.benefit_room(c.member_id, b.id, c.service_date, c.id, false) room
          WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() $$;

        -- Our program cannot forget this: whoever saves a decision also uses up the benefit, and more than what is left is refused.
        CREATE FUNCTION app.use_benefit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE f record; room record; v_units int;
          BEGIN
            IF NEW.allowed = 0 THEN
              RETURN NULL;
            END IF;
            SELECT c.id AS claim_id, c.insurer_id, c.member_id, c.service_date, b.id AS benefit_id, b.code, l.quantity, least(l.unit_price, s.price) AS cap INTO f
              FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_lines l ON l.id = NEW.line_id
              JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code JOIN app.plan_benefits b ON b.id = s.benefit_id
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
        CREATE TRIGGER use_benefit AFTER INSERT ON app.claim_decision_lines FOR EACH ROW EXECUTE FUNCTION app.use_benefit();

        -- A newer decision, a second reviewer who sends it back, and a reversed payment give the benefit back.
        CREATE FUNCTION app.give_benefit_back() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            UPDATE app.benefit_uses u SET released_at = now() WHERE u.released_at IS NULL AND u.claim_id = CASE TG_TABLE_NAME
              WHEN 'claims' THEN (to_jsonb(NEW) ->> 'id')::uuid WHEN 'claim_decisions' THEN (to_jsonb(NEW) ->> 'claim_id')::uuid
              ELSE (SELECT d.claim_id FROM app.claim_decisions d WHERE d.id = (to_jsonb(NEW) ->> 'decision_id')::uuid) END;
            RETURN NULL;
          END $$;
        CREATE TRIGGER give_benefit_back AFTER INSERT ON app.claim_decisions FOR EACH ROW EXECUTE FUNCTION app.give_benefit_back();
        CREATE TRIGGER give_benefit_back AFTER INSERT ON app.decision_confirmations FOR EACH ROW WHEN (NOT NEW.agreed) EXECUTE FUNCTION app.give_benefit_back();
        CREATE TRIGGER give_benefit_back AFTER UPDATE OF state ON app.claims FOR EACH ROW WHEN (NEW.state = 'Reversed' AND OLD.state <> 'Reversed') EXECUTE FUNCTION app.give_benefit_back();

        ---------------------------------------------------------------- the same amounts everywhere
        CREATE FUNCTION app.insurer_part(p_amount numeric, p_percent numeric, p_fixed numeric) RETURNS numeric LANGUAGE sql IMMUTABLE SET search_path = '' AS
          $$ SELECT CASE WHEN p_fixed IS NOT NULL THEN p_amount - least(p_fixed, p_amount) ELSE p_amount - round(p_amount * p_percent / 100, 2) END $$;
        CREATE OR REPLACE FUNCTION app.hint_claim(p_claim uuid) RETURNS jsonb LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT jsonb_build_object('id', c.id, 'clinic', o.display_name, 'day', c.service_date,
            'expected', COALESCE(sum(CASE WHEN s.is_covered THEN app.insurer_part(least(l.unit_price, s.price) * l.quantity, s.member_percent, s.member_fixed) ELSE 0 END), 0)::text,
            'items', COALESCE(jsonb_agg(jsonb_build_object('code', l.service_code, 'quantity', l.quantity, 'unitPrice', l.unit_price::text, 'planPrice', s.price::text)
              ORDER BY l.position) FILTER (WHERE l.id IS NOT NULL), '[]'))
          FROM app.claims c JOIN app.organizations o ON o.id = c.provider_id JOIN app.enrollments e ON e.id = c.enrollment_id
          JOIN LATERAL (SELECT r.id FROM app.claim_revisions r WHERE r.claim_id = c.id AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1) r ON true
          LEFT JOIN app.claim_lines l ON l.revision_id = r.id
          LEFT JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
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
                AND b.released_at IS NULL AND b.claim_id <> c.id), 0))::text,
              'earlierAllowed', (SELECT d.allowed::text FROM app.claim_decisions d WHERE d.claim_id = c.id AND app.is_effective(d.id) AND c.state IN ('AppealPending', 'UnderReview')
                ORDER BY d.round DESC LIMIT 1),
              'contract', (SELECT jsonb_build_object('from', p.starts_on, 'to', p.ends_on) FROM app.provider_contracts p WHERE p.provider_id = c.provider_id AND p.insurer_id = c.insurer_id
                AND c.service_date BETWEEN p.starts_on AND COALESCE(p.ends_on, 'infinity') LIMIT 1),
              'enrollment', jsonb_build_object('from', e.starts_on, 'to', e.ends_on, 'first', app.first_enrolled_on(e.id), 'planFrom', v.starts_on, 'planTo', v.ends_on),
              'services', COALESCE((SELECT jsonb_agg(jsonb_build_object('code', s.code, 'isCovered', s.is_covered, 'price', s.price::text, 'memberPercent', s.member_percent, 'waitingDays', s.waiting_days,
                  'memberFixed', s.member_fixed::text, 'benefitId', s.benefit_id, 'unitsLeft', room.units_left, 'amountLeft', room.amount_left::text))
                FROM app.plan_services s LEFT JOIN LATERAL app.benefit_room(c.member_id, s.benefit_id, c.service_date, c.id, false) room ON true WHERE s.plan_version_id = v.id AND s.code IN (SELECT l.service_code FROM app.claim_lines l WHERE l.revision_id = r.id)), '[]'),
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
            member_fixed numeric, benefit_id uuid, units_left int, amount_left numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT c.starts_on, c.ends_on, e.id, e.starts_on, e.ends_on,
            -- Waiting periods count from the start of unbroken enrollment, so a renewal does not restart them.
            (WITH RECURSIVE unbroken AS (
               SELECT e.starts_on AS starts_on
               UNION SELECT earlier.starts_on FROM app.enrollments earlier JOIN unbroken u ON earlier.member_id = m.id AND earlier.ends_on = u.starts_on - 1)
             SELECT min(u.starts_on) FROM unbroken u),
            p.name, v.starts_on, v.ends_on, s.is_covered, s.price, s.member_percent, s.waiting_days,
            s.member_fixed, s.benefit_id, room.units_left, room.amount_left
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

        -- The member's own plan: its rules, still without prices.
        DROP FUNCTION app.my_services();
        CREATE FUNCTION app.my_services() RETURNS TABLE (enrollment_id uuid, description varchar, is_covered boolean, member_percent numeric, waiting_days int, member_fixed numeric,
            category varchar, benefit varchar, amount_limit numeric, times int, every_months int, exclusions varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT e.id, s.description, s.is_covered, s.member_percent, s.waiting_days, s.member_fixed, s.category, b.name, b.amount_limit, b.times, b.every_months, b.exclusions
             FROM app.enrollments e JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id
             WHERE e.member_id IN (SELECT x.id FROM app.my_members() x) $$;

        REVOKE ALL ON FUNCTION app.benefit_room(uuid, uuid, date, uuid, boolean), app.claim_benefits(uuid), app.use_benefit(), app.give_benefit_back(), app.insurer_part(numeric, numeric, numeric),
          app.coverage_facts(uuid, varchar, date, date, varchar), app.my_services() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.claim_benefits(uuid), app.coverage_facts(uuid, varchar, date, date, varchar), app.my_services() TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
