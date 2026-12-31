using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Estimates for the patient (ADR-041). They are written once, set nothing aside, and no function about claims or approvals reads them.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261231200403_QuotationSecurity")]
public sealed class QuotationSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.quotations ADD CONSTRAINT quotations_rules CHECK (services BETWEEN 1 AND 50 AND other_services BETWEEN 0 AND 50 AND valid_until > created_at
          AND (chosen_option IS NULL) = (chosen_by IS NULL) AND (chosen_option IS NULL) = (chosen_at IS NULL) AND (chosen_option IS NULL OR chosen_option = 1 OR (chosen_option = 2 AND other_services > 0)));
        ALTER TABLE app.quotation_lines ADD CONSTRAINT quotation_lines_rules CHECK (option IN (1, 2) AND position >= 1 AND quantity BETWEEN 1 AND 1000 AND amount = quantity * unit_price
          AND allowed BETWEEN 0 AND amount AND insurer_pays BETWEEN 0 AND allowed AND insurer_pays_if_agreed BETWEEN 0 AND amount);

        ---------------------------------------------------------------- one calculation, asked earlier
        CREATE OR REPLACE FUNCTION app.active_holds(p_member uuid, p_except uuid, p_only_effective boolean)
         RETURNS TABLE(insurer_id uuid, plan_version_id uuid, benefit_id uuid, benefit_code character varying, service_date date, units integer, amount numeric, frames integer, lenses integer, larger_id uuid)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT h.insurer_id, h.plan_version_id, h.benefit_id, h.benefit_code, h.service_date, h.units, h.amount, h.frames, h.lenses, h.larger_id
          FROM app.authorization_holds h JOIN app.authorizations a ON a.id = h.authorization_id
          WHERE h.member_id = p_member AND h.released_at IS NULL AND (h.held_until IS NULL OR h.held_until >= app.today() OR h.kept_by IS NOT NULL)
            AND (NOT p_only_effective OR a.state IN ('Approved', 'PartiallyApproved'))
            AND NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.claim_id = p_except AND k.authorization_id = h.authorization_id AND k.ended_at IS NULL)
            -- For an estimate, a visit's own approvals are not somebody else's use: its claim would link them.
            AND NOT EXISTS (SELECT FROM app.visits v WHERE v.id = p_except AND a.visit_id = v.id AND a.state IN ('Approved', 'PartiallyApproved') AND v.service_date BETWEEN a.valid_from AND a.valid_until
              AND NOT EXISTS (SELECT FROM app.claim_authorizations k JOIN app.claims c ON c.id = k.claim_id WHERE k.authorization_id = a.id AND k.ended_at IS NULL AND c.visit_id IS DISTINCT FROM v.id))
            AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
              WHERE d.claim_id = h.kept_by AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = d.claim_id)
                AND CASE WHEN p_only_effective THEN NOT d.needs_second_approval OR COALESCE(k.agreed, false) ELSE COALESCE(k.agreed, true) END) $$;
        -- Every service of one person's plan with what is left, as a clinic may know it: a decision that waits for its second reviewer is not counted.
        -- p_except is a claim or a visit whose own approvals do not count against it. Only the functions below may ask.
        CREATE FUNCTION app.care_facts(p_enrollment uuid, p_provider uuid, p_date date, p_except uuid) RETURNS TABLE (contract_starts_on date, contract_ends_on date, enrolled_from date, enrolled_to date, first_enrolled_on date, plan_starts_on date, plan_ends_on date, yearly_left numeric,
            code varchar, description varchar, is_covered boolean, price numeric, member_percent numeric, member_fixed numeric, waiting_days int, needs_authorization boolean, part varchar,
            benefit_id uuid, benefit varchar, units_left int, amount_left numeric, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT c.starts_on, c.ends_on, e.starts_on, e.ends_on, app.first_enrolled_on(e.id), v.starts_on, v.ends_on,
            greatest(v.annual_limit - COALESCE((SELECT sum(r.amount) FROM app.benefit_reservations r WHERE r.member_id = e.member_id AND r.plan_version_id = v.id AND r.released_at IS NULL
                AND r.claim_id IS DISTINCT FROM p_except AND app.is_effective(r.decision_id)), 0)
              - COALESCE((SELECT sum(h.amount) FROM app.active_holds(e.member_id, p_except, true) h WHERE h.plan_version_id = v.id), 0), 0),
            s.code, s.description, s.is_covered, s.price, s.member_percent, s.member_fixed, s.waiting_days, s.needs_authorization, s.part,
            b.id, b.name, room.units_left, room.amount_left, room.frames_left, room.lenses_left, room.larger_id, room.larger, room.larger_left
          FROM app.enrollments e JOIN app.plan_versions v ON v.id = e.plan_version_id AND v.status = 'Published' JOIN app.plan_services s ON s.plan_version_id = v.id
          LEFT JOIN app.provider_contracts c ON c.insurer_id = v.insurer_id AND c.provider_id = p_provider AND p_date BETWEEN c.starts_on AND COALESCE(c.ends_on, 'infinity')
          LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id LEFT JOIN LATERAL app.benefit_room(e.member_id, b.id, p_date, p_except, true) room ON true WHERE e.id = p_enrollment $$;
        -- Answers only for a question that this person has just recorded, about the patient of an open visit.
        CREATE FUNCTION app.quotation_facts(p_visit uuid) RETURNS TABLE (contract_starts_on date, contract_ends_on date, enrolled_from date, enrolled_to date, first_enrolled_on date, plan_starts_on date, plan_ends_on date, yearly_left numeric,
            code varchar, description varchar, is_covered boolean, price numeric, member_percent numeric, member_fixed numeric, waiting_days int, needs_authorization boolean, part varchar,
            benefit_id uuid, benefit varchar, units_left int, amount_left numeric, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT f.* FROM app.visits v JOIN app.eligibility_checks k ON k.id = v.eligibility_check_id CROSS JOIN LATERAL app.care_facts(v.enrollment_id, v.provider_id, v.service_date, v.id) f
          WHERE v.id = p_visit AND v.provider_id = app.current_org_id() AND app.clinic_may(3) AND v.state = 'Open' AND k.service_code IS NULL AND k.outcome = 'Covered' AND k.checked_by = app.current_user_id()
            AND k.expires_at > now() AND app.has_contract_today(v.insurer_id) $$;
        -- For a claim that can still change, while its coverage check or the one of its visit is fresh. Otherwise an old draft would be a window into the patient's cover.
        CREATE FUNCTION app.claim_facts(p_claim uuid) RETURNS TABLE (contract_starts_on date, contract_ends_on date, enrolled_from date, enrolled_to date, first_enrolled_on date, plan_starts_on date, plan_ends_on date, yearly_left numeric,
            code varchar, description varchar, is_covered boolean, price numeric, member_percent numeric, member_fixed numeric, waiting_days int, needs_authorization boolean, part varchar,
            benefit_id uuid, benefit varchar, units_left int, amount_left numeric, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT f.* FROM app.claims c LEFT JOIN app.visits v ON v.id = c.visit_id CROSS JOIN LATERAL app.care_facts(c.enrollment_id, c.provider_id, c.service_date, c.id) f
          WHERE c.id = p_claim AND c.provider_id = app.current_org_id() AND app.clinic_may(2) AND c.state IN ('Draft', 'NeedsInformation') AND app.has_contract_today(c.insurer_id)
            AND EXISTS (SELECT FROM app.eligibility_checks k WHERE k.id IN (c.eligibility_check_id, v.eligibility_check_id) AND k.expires_at > now()) $$;
        -- What the insurer agreed to for this visit and no other claim uses. No code, reason or note.
        CREATE FUNCTION app.visit_agreed(p_visit uuid) RETURNS TABLE (code varchar, eye varchar, line_id uuid, units int, unit_cap numeric, allowed numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT o.service_code, o.eye, o.id, dl.units, dl.unit_cap, dl.allowed FROM app.visits v JOIN app.authorizations a ON a.visit_id = v.id AND a.state IN ('Approved', 'PartiallyApproved')
            AND v.service_date BETWEEN a.valid_from AND a.valid_until JOIN app.authorization_decisions d ON d.authorization_id = a.id
            AND d.round = (SELECT max(x.round) FROM app.authorization_decisions x WHERE x.authorization_id = a.id)
          JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id AND dl.allowed > 0 JOIN app.authorization_lines o ON o.id = dl.line_id
          WHERE v.id = p_visit AND v.provider_id = app.current_org_id() AND app.clinic_may(3) AND v.state = 'Open'
            AND NOT EXISTS (SELECT FROM app.claim_authorizations k JOIN app.claims c ON c.id = k.claim_id WHERE k.authorization_id = a.id AND k.ended_at IS NULL AND c.visit_id IS DISTINCT FROM v.id) $$;

        ---------------------------------------------------------------- written once
        CREATE FUNCTION app.guard_quotation() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v app.visits;
          BEGIN
            SELECT * INTO v FROM app.visits x WHERE x.id = NEW.visit_id FOR UPDATE;
            IF (v.provider_id = app.current_org_id() AND v.state = 'Open' AND app.today() <= v.service_date + 14 AND v.version = NEW.visit_version AND CASE WHEN TG_OP = 'INSERT'
                THEN NEW.created_by = app.current_user_id() AND NEW.chosen_option IS NULL AND NEW.valid_until BETWEEN now() + interval '23 hours' AND now() + interval '25 hours'
                ELSE OLD.chosen_option IS NULL AND NEW.chosen_option IS NOT NULL AND NEW.chosen_by = app.current_user_id() AND OLD.valid_until > now() END) IS NOT TRUE THEN
              RAISE EXCEPTION 'This quotation cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_quotation BEFORE INSERT OR UPDATE ON app.quotations FOR EACH ROW EXECUTE FUNCTION app.guard_quotation();
        CREATE FUNCTION app.guard_quotation_line() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            -- The number of services was fixed with the quotation, so nothing can be added to it later.
            IF NOT EXISTS (SELECT FROM app.quotations q JOIN app.visits v ON v.id = q.visit_id WHERE q.id = NEW.quotation_id AND v.provider_id = app.current_org_id() AND q.created_by = app.current_user_id()
                AND q.chosen_option IS NULL AND NEW.position <= CASE NEW.option WHEN 1 THEN q.services ELSE q.other_services END
                AND EXISTS (SELECT FROM app.visit_services(v.id) s WHERE s.code = NEW.service_code AND s.description = NEW.description)) THEN
              RAISE EXCEPTION 'This quotation cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_quotation_line BEFORE INSERT ON app.quotation_lines FOR EACH ROW EXECUTE FUNCTION app.guard_quotation_line();

        ---------------------------------------------------------------- the patient, or a verified parent
        CREATE FUNCTION app.my_quotations() RETURNS TABLE (id uuid, clinic varchar, insurer varchar, service_date date, made_at timestamptz, valid_until timestamptz, is_current boolean, chosen_option int) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT x.* FROM (SELECT DISTINCT ON (v.id) q.id, p.display_name, i.display_name, v.service_date, q.created_at AS made_at, q.valid_until,
              q.chosen_option IS NULL AND q.valid_until > now() AND v.state = 'Open' AND v.version = q.visit_version AND app.today() <= v.service_date + 14, q.chosen_option
            FROM app.quotations q JOIN app.visits v ON v.id = q.visit_id JOIN app.organizations p ON p.id = v.provider_id JOIN app.organizations i ON i.id = v.insurer_id
            WHERE v.member_id IN (SELECT m.id FROM app.viewed_members() m) AND q.created_at > now() - interval '90 days' ORDER BY v.id, q.visit_version DESC) x ORDER BY x.made_at DESC LIMIT 50 $$;
        CREATE FUNCTION app.my_quotation_lines() RETURNS TABLE (quotation_id uuid, option int, description varchar, quantity int, amount numeric, eye varchar, finding varchar, allowed numeric, insurer_pays numeric, insurer_pays_if_agreed numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT l.quotation_id, l.option, l.description, l.quantity, l.amount, l.eye, l.finding, l.allowed, l.insurer_pays, l.insurer_pays_if_agreed
          FROM app.my_quotations() q JOIN app.quotation_lines l ON l.quotation_id = q.id ORDER BY l.quotation_id, l.option, l.position $$;

        ---------------------------------------------------------------- who may do what. The insurer has no way in.
        ALTER TABLE app.quotations ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.quotation_lines ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.quotations, app.quotation_lines TO zubeclaim_app;
        GRANT UPDATE (chosen_option, chosen_by, chosen_at) ON app.quotations TO zubeclaim_app;
        CREATE POLICY read_quotations ON app.quotations FOR SELECT TO zubeclaim_app USING (visit_id IN (SELECT v.id FROM app.visits v));
        CREATE POLICY make_quotations ON app.quotations FOR INSERT TO zubeclaim_app WITH CHECK (visit_id IN (SELECT v.id FROM app.visits v));
        CREATE POLICY choose_quotations ON app.quotations FOR UPDATE TO zubeclaim_app USING (visit_id IN (SELECT v.id FROM app.visits v));
        CREATE POLICY read_quotation_lines ON app.quotation_lines FOR SELECT TO zubeclaim_app USING (quotation_id IN (SELECT q.id FROM app.quotations q));
        CREATE POLICY add_quotation_lines ON app.quotation_lines FOR INSERT TO zubeclaim_app WITH CHECK (quotation_id IN (SELECT q.id FROM app.quotations q));
        CREATE POLICY front_or_insurance_desk ON app.quotations AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(3))) WITH CHECK ((SELECT app.clinic_may(3)));
        CREATE POLICY front_or_insurance_desk ON app.quotation_lines AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(3))) WITH CHECK ((SELECT app.clinic_may(3)));
        REVOKE ALL ON FUNCTION app.care_facts(uuid, uuid, date, uuid), app.quotation_facts(uuid), app.claim_facts(uuid), app.visit_agreed(uuid), app.guard_quotation(), app.guard_quotation_line(), app.my_quotations(), app.my_quotation_lines() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.quotation_facts(uuid), app.claim_facts(uuid), app.visit_agreed(uuid), app.my_quotations(), app.my_quotation_lines() TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
