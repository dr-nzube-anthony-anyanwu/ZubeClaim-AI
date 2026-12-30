using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Honest optical limits (ADR-036): pairs of glasses counted by their parts, a larger limit above a benefit, money within months, and the eye as a label.
/// Everything new is empty for existing plans, so they calculate as before.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261230121500_OpticalSecurity")]
public sealed class OpticalSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.plan_benefits ADD CONSTRAINT plan_benefits_rules CHECK (counting IN ('Pieces', 'Pairs') AND (counting = 'Pieces' OR times IS NOT NULL)
          AND (money_months IS NULL OR (money_months BETWEEN 1 AND 60 AND amount_limit IS NOT NULL)) AND (NOT is_larger OR (amount_limit IS NOT NULL AND times IS NULL AND larger_id IS NULL))
          AND (is_larger OR counts_from IS NULL) AND larger_id IS DISTINCT FROM id AND NOT code = ANY(continues));
        ALTER TABLE app.plan_services ADD CONSTRAINT plan_services_part CHECK (part IN ('None', 'Frame', 'Lens', 'CompleteGlasses', 'Extra'));
        ALTER TABLE app.claim_lines ADD CONSTRAINT claim_lines_eye CHECK (eye IN ('NotStated', 'Right', 'Left', 'Both', 'NotApplicable'));
        ALTER TABLE app.authorization_lines ADD CONSTRAINT authorization_lines_eye CHECK (eye IN ('NotStated', 'Right', 'Left', 'Both', 'NotApplicable'));
        ALTER TABLE app.benefit_uses ADD CONSTRAINT benefit_uses_parts CHECK (frames >= 0 AND lenses >= 0);
        ALTER TABLE app.authorization_holds ADD CONSTRAINT authorization_holds_parts CHECK (frames >= 0 AND lenses >= 0);
        -- One level only, and a benefit that counts pairs knows what each of its services is.
        CREATE FUNCTION app.guard_benefit_rules() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF TG_TABLE_NAME = 'plan_benefits' THEN
              IF (to_jsonb(NEW) ->> 'larger_id') IS NOT NULL AND NOT EXISTS (SELECT FROM app.plan_benefits l WHERE l.id = (to_jsonb(NEW) ->> 'larger_id')::uuid AND l.is_larger) THEN
                RAISE EXCEPTION 'Only a larger limit can stand above a benefit' USING ERRCODE = 'ZC003';
              END IF;
            ELSIF to_jsonb(NEW) ->> 'part' = 'None' AND EXISTS (SELECT FROM app.plan_benefits b WHERE b.id = (to_jsonb(NEW) ->> 'benefit_id')::uuid AND b.counting = 'Pairs') THEN
              RAISE EXCEPTION 'A service of this benefit needs its part of the glasses' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_rules BEFORE INSERT OR UPDATE ON app.plan_benefits FOR EACH ROW EXECUTE FUNCTION app.guard_benefit_rules();
        CREATE TRIGGER guard_rules BEFORE INSERT OR UPDATE ON app.plan_services FOR EACH ROW EXECUTE FUNCTION app.guard_benefit_rules();

        -- One pair is one frame and two lenses. Without a mark, the category says what a piece was, so later rules can count earlier use.
        CREATE FUNCTION app.glasses_parts(p_part varchar, p_category varchar) RETURNS TABLE (frames int, lenses int) LANGUAGE sql IMMUTABLE SET search_path = '' AS $$
          SELECT CASE WHEN p_part IN ('Frame', 'CompleteGlasses') OR (p_part = 'None' AND p_category = 'Frames') THEN 1 ELSE 0 END,
            CASE WHEN p_part = 'CompleteGlasses' THEN 2 WHEN p_part = 'Lens' OR (p_part = 'None' AND p_category = 'Lenses') THEN 1 ELSE 0 END $$;
        -- Earlier uses get the same note. No decision, amount or number of pieces changes.
        UPDATE app.benefit_uses u SET frames = u.units * parts.frames, lenses = u.units * parts.lenses
          FROM app.claim_decision_lines dl JOIN app.claim_lines l ON l.id = dl.line_id JOIN app.claim_revisions r ON r.id = l.revision_id JOIN app.claims c ON c.id = r.claim_id
          JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
          CROSS JOIN LATERAL app.glasses_parts(s.part, s.category) parts WHERE dl.id = u.decision_line_id;
        UPDATE app.authorization_holds h SET frames = h.units * parts.frames, lenses = h.units * parts.lenses
          FROM app.authorization_decision_lines dl JOIN app.authorization_lines l ON l.id = dl.line_id JOIN app.authorizations a ON a.id = l.authorization_id
          JOIN app.enrollments e ON e.id = a.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
          CROSS JOIN LATERAL app.glasses_parts(s.part, s.category) parts WHERE dl.id = h.decision_line_id;

        ---------------------------------------------------------------- what is left
        DROP FUNCTION app.active_holds(uuid, uuid, boolean);
        CREATE FUNCTION app.active_holds(p_member uuid, p_except uuid, p_only_effective boolean) RETURNS TABLE (insurer_id uuid, plan_version_id uuid, benefit_id uuid, benefit_code varchar,
            service_date date, units int, amount numeric, frames int, lenses int, larger_id uuid) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT h.insurer_id, h.plan_version_id, h.benefit_id, h.benefit_code, h.service_date, h.units, h.amount, h.frames, h.lenses, h.larger_id
          FROM app.authorization_holds h JOIN app.authorizations a ON a.id = h.authorization_id
          WHERE h.member_id = p_member AND h.released_at IS NULL AND (h.held_until IS NULL OR h.held_until >= app.today() OR h.kept_by IS NOT NULL)
            AND (NOT p_only_effective OR a.state IN ('Approved', 'PartiallyApproved'))
            AND NOT EXISTS (SELECT FROM app.claims c WHERE c.id = p_except AND c.authorization_id = h.authorization_id)
            AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
              WHERE d.claim_id = h.kept_by AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = d.claim_id)
                AND CASE WHEN p_only_effective THEN NOT d.needs_second_approval OR COALESCE(k.agreed, false) ELSE COALESCE(k.agreed, true) END) $$;
        -- One limit by itself. A use counts by the benefit's code, by the codes it continues and, for a larger limit, also from the benefits below it.
        -- "In 24 months" must hold for every 24 months that include the date. The fullest such period begins on this date or on the date of a use.
        CREATE FUNCTION app.limit_room(p_member uuid, p_benefit uuid, p_date date, p_except uuid, p_only_effective boolean)
          RETURNS TABLE (units_left int, amount_left numeric, frames_left int, lenses_left int) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          WITH b AS (SELECT * FROM app.plan_benefits x WHERE x.id = p_benefit),
            every_use AS (SELECT x.benefit_id, x.larger_id, x.benefit_code AS code, x.service_date AS d, x.units, x.frames, x.lenses, x.amount FROM app.benefit_uses x JOIN b ON x.insurer_id = b.insurer_id
                WHERE x.member_id = p_member AND x.released_at IS NULL AND x.claim_id IS DISTINCT FROM p_except AND (NOT p_only_effective OR app.is_effective(x.decision_id))
              UNION ALL SELECT h.benefit_id, h.larger_id, h.benefit_code, h.service_date, h.units, h.frames, h.lenses, h.amount FROM b CROSS JOIN LATERAL app.active_holds(p_member, p_except, p_only_effective) h
                WHERE h.insurer_id = b.insurer_id),
            u AS (SELECT e.* FROM every_use e CROSS JOIN b LEFT JOIN app.plan_benefits above ON above.id = e.larger_id
              WHERE (e.code = b.code OR e.code = ANY(b.continues) OR (b.is_larger AND (above.code = b.code OR above.code = ANY(b.continues)))) AND (b.counts_from IS NULL OR e.d >= b.counts_from)),
            starts AS (SELECT p_date AS d UNION SELECT u.d FROM u WHERE u.d <= p_date),
            pieces AS (SELECT COALESCE(max(x.units), 0) AS units, COALESCE(max(x.frames), 0) AS frames, COALESCE(max(x.lenses), 0) AS lenses FROM (
              SELECT sum(u.units) AS units, sum(u.frames) AS frames, sum(u.lenses) AS lenses FROM b CROSS JOIN starts s JOIN u ON u.d >= s.d AND u.d < (s.d + make_interval(months => b.every_months))::date
                WHERE s.d = p_date OR (s.d + make_interval(months => b.every_months))::date > p_date GROUP BY s.d) x),
            money AS (SELECT CASE WHEN b.money_months IS NULL THEN COALESCE((SELECT sum(u.amount) FROM u WHERE b.id IN (u.benefit_id, u.larger_id)), 0)
              ELSE COALESCE((SELECT max(x.amount) FROM (SELECT sum(u.amount) AS amount FROM starts s JOIN u ON u.d >= s.d AND u.d < (s.d + make_interval(months => b.money_months))::date
                WHERE s.d = p_date OR (s.d + make_interval(months => b.money_months))::date > p_date GROUP BY s.d) x), 0) END AS amount FROM b)
          SELECT CASE WHEN b.times IS NOT NULL AND b.counting = 'Pieces' THEN greatest(b.times - pieces.units, 0)::int END,
            CASE WHEN b.amount_limit IS NOT NULL THEN greatest(b.amount_limit - money.amount, 0) END,
            CASE WHEN b.counting = 'Pairs' THEN greatest(b.times - pieces.frames, 0)::int END, CASE WHEN b.counting = 'Pairs' THEN greatest(2 * b.times - pieces.lenses, 0)::int END
          FROM b CROSS JOIN pieces CROSS JOIN money $$;
        -- A benefit together with the larger limit above it. Every page and every check asks this function.
        DROP FUNCTION app.benefit_room(uuid, uuid, date, uuid, boolean);
        CREATE FUNCTION app.benefit_room(p_member uuid, p_benefit uuid, p_date date, p_except uuid, p_only_effective boolean)
          RETURNS TABLE (units_left int, amount_left numeric, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT own.units_left, own.amount_left, own.frames_left, own.lenses_left, above.id, above.name, up.amount_left
          FROM app.plan_benefits b CROSS JOIN LATERAL app.limit_room(p_member, b.id, p_date, p_except, p_only_effective) own
          LEFT JOIN app.plan_benefits above ON above.id = b.larger_id LEFT JOIN LATERAL app.limit_room(p_member, above.id, p_date, p_except, p_only_effective) up ON true
          WHERE b.id = p_benefit $$;
        DROP FUNCTION app.claim_benefits(uuid);
        CREATE FUNCTION app.claim_benefits(p_claim uuid) RETURNS TABLE (benefit_id uuid, units_left int, amount_left numeric, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT b.id, room.units_left, room.amount_left, room.frames_left, room.lenses_left, room.larger_id, room.larger, room.larger_left FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.plan_benefits b ON b.plan_version_id = e.plan_version_id
          CROSS JOIN LATERAL app.benefit_room(c.member_id, b.id, c.service_date, c.id, false) room
          WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() $$;
        DROP FUNCTION app.authorization_room(uuid);
        CREATE FUNCTION app.authorization_room(p_authorization uuid) RETURNS TABLE (benefit_id uuid, units_left int, amount_left numeric, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT b.id, room.units_left, room.amount_left, room.frames_left, room.lenses_left, room.larger_id, room.larger, room.larger_left FROM app.authorizations a JOIN app.enrollments e ON e.id = a.enrollment_id JOIN app.plan_benefits b ON b.plan_version_id = e.plan_version_id
          CROSS JOIN LATERAL app.benefit_room(a.member_id, b.id, a.treatment_date, NULL, false) room WHERE a.id = p_authorization AND a.insurer_id = app.current_org_id() $$;

        ---------------------------------------------------------------- the eye: a label that limits what an authorization fits, and never raises a limit
        CREATE FUNCTION app.eye_fits(p_agreed varchar, p_claimed varchar) RETURNS boolean LANGUAGE sql IMMUTABLE SET search_path = '' AS
          $$ SELECT p_agreed = p_claimed OR p_agreed IN ('NotStated', 'NotApplicable') AND p_claimed NOT IN ('Right', 'Left', 'Both') OR p_agreed = 'NotStated' OR (p_agreed = 'Both' AND p_claimed IN ('Right', 'Left')) $$;
        DROP FUNCTION app.authorized_service(uuid, varchar);
        CREATE FUNCTION app.authorized_service(p_claim uuid, p_code varchar, p_eye varchar) RETURNS TABLE (line_id uuid, units int, unit_cap numeric, allowed numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT l.id, dl.units, dl.unit_cap, dl.allowed FROM app.claims c JOIN app.authorizations a ON a.id = c.authorization_id AND a.provider_id = c.provider_id
            AND a.member_id = c.member_id AND a.enrollment_id = c.enrollment_id AND a.state IN ('Approved', 'PartiallyApproved') AND c.service_date BETWEEN a.valid_from AND a.valid_until
          JOIN app.authorization_decisions d ON d.authorization_id = a.id AND d.round = (SELECT max(x.round) FROM app.authorization_decisions x WHERE x.authorization_id = a.id)
          JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id AND dl.allowed > 0 JOIN app.authorization_lines l ON l.id = dl.line_id AND l.service_code = p_code AND app.eye_fits(l.eye, p_eye)
          WHERE c.id = p_claim $$;
        DROP FUNCTION app.claim_authorized(uuid);
        CREATE FUNCTION app.claim_authorized(p_claim uuid) RETURNS TABLE (code varchar, eye varchar, line_id uuid, units int, unit_cap numeric, allowed numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, i.eye, agreed.line_id, agreed.units, agreed.unit_cap, agreed.allowed FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id
          CROSS JOIN LATERAL (SELECT DISTINCT l.service_code, l.eye FROM app.claim_revisions r JOIN app.claim_lines l ON l.revision_id = r.id WHERE r.claim_id = c.id) i
          JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.needs_authorization AND s.code = i.service_code LEFT JOIN LATERAL app.authorized_service(c.id, s.code, i.eye) agreed ON true
          WHERE c.id = p_claim AND (c.provider_id = app.current_org_id() OR (c.insurer_id = app.current_org_id() AND c.state NOT IN ('Draft', 'Cancelled'))) $$;
        -- For the clinic before it sends: services whose eye the plan wants to know.
        CREATE FUNCTION app.claim_eyes_missing(p_claim uuid) RETURNS TABLE (code varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT DISTINCT l.service_code FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_revisions r ON r.claim_id = c.id AND r.number = c.current_revision
          JOIN app.claim_lines l ON l.revision_id = r.id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
          WHERE c.id = p_claim AND c.provider_id = app.current_org_id() AND s.asks_eye AND l.eye NOT IN ('Right', 'Left', 'Both') $$;
        CREATE FUNCTION app.guard_eyes() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF EXISTS (SELECT FROM app.claim_revisions r JOIN app.claim_lines l ON l.revision_id = r.id JOIN app.enrollments e ON e.id = NEW.enrollment_id
                LEFT JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
                WHERE r.claim_id = NEW.id AND r.number = NEW.current_revision AND ((s.asks_eye AND l.eye NOT IN ('Right', 'Left', 'Both'))
                  OR (l.eye IN ('Right', 'Left', 'Both') AND EXISTS (SELECT FROM app.claim_lines o WHERE o.revision_id = r.id AND o.id <> l.id AND o.service_code = l.service_code AND o.eye = l.eye)))) THEN
              RAISE EXCEPTION 'Name the eye once for each service' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_eyes BEFORE UPDATE OF state ON app.claims FOR EACH ROW WHEN (NEW.state <> OLD.state AND NEW.state IN ('Submitted', 'Resubmitted')) EXECUTE FUNCTION app.guard_eyes();
        DROP FUNCTION app.authorizable_services(uuid);
        CREATE FUNCTION app.authorizable_services(p_check uuid) RETURNS TABLE (code varchar, description varchar, price numeric, asks_eye boolean) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, s.description, s.price, s.asks_eye FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
          WHERE k.id = p_check AND k.provider_id = app.current_org_id() AND k.expires_at > now() AND k.service_date BETWEEN e.starts_on AND e.ends_on
            AND app.has_contract_today(k.insurer_id) AND s.needs_authorization $$;
        -- One request names each service once, or once for the right and once for the left eye.
        CREATE OR REPLACE FUNCTION app.guard_authorization_line() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NOT EXISTS (SELECT FROM app.authorizations a CROSS JOIN LATERAL app.authorizable_services(a.eligibility_check_id) s
                WHERE a.id = NEW.authorization_id AND a.state = 'Requested' AND a.version = 1 AND s.code = NEW.service_code AND s.description = NEW.description
                  AND (NOT s.asks_eye OR NEW.eye IN ('Right', 'Left', 'Both')))
              OR EXISTS (SELECT FROM app.authorization_lines l WHERE l.authorization_id = NEW.authorization_id AND l.service_code = NEW.service_code
                AND (l.eye, NEW.eye) NOT IN (('Right', 'Left'), ('Left', 'Right'))) THEN
              RAISE EXCEPTION 'This service cannot be requested' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE OR REPLACE FUNCTION app.require_authorization() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v_claim uuid; v_code varchar; v_eye varchar; agreed record; used record;
          BEGIN
            SELECT c.id, l.service_code, l.eye INTO v_claim, v_code, v_eye FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id
              JOIN app.claim_lines l ON l.id = NEW.line_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code AND s.needs_authorization
              WHERE d.id = NEW.decision_id;
            IF NOT FOUND OR NEW.allowed = 0 THEN
              RETURN NULL;
            END IF;
            SELECT * INTO agreed FROM app.authorized_service(v_claim, v_code, v_eye);
            -- Right and left may share one authorization for both eyes, so everything that uses the same one is added up.
            SELECT sum(x.allowed) AS allowed, sum(ceil(x.allowed / NULLIF(least(l.unit_price, agreed.unit_cap), 0))) AS units, bool_and(x.allowed <= l.quantity * least(l.unit_price, agreed.unit_cap)) AS fits INTO used
              FROM app.claim_decision_lines x JOIN app.claim_lines l ON l.id = x.line_id CROSS JOIN LATERAL app.authorized_service(v_claim, l.service_code, l.eye) same
              WHERE x.decision_id = NEW.decision_id AND x.allowed > 0 AND same.line_id = agreed.line_id;
            IF (used.allowed <= agreed.allowed AND used.units <= agreed.units AND used.fits) IS NOT TRUE THEN
              RAISE EXCEPTION 'More than what was authorized' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NULL;
          END $$;
        -- A coating or tint is paid only with a lens of the same claim. Checked at the end, because the lines arrive one by one.
        CREATE FUNCTION app.require_lens() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF EXISTS (SELECT FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_lines l ON l.id = NEW.line_id
                JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code AND s.part = 'Extra' JOIN app.plan_benefits b ON b.id = s.benefit_id AND b.counting = 'Pairs'
                WHERE d.id = NEW.decision_id AND NOT EXISTS (SELECT FROM app.claim_decision_lines x JOIN app.claim_lines o ON o.id = x.line_id
                  JOIN app.plan_services t ON t.plan_version_id = e.plan_version_id AND t.code = o.service_code AND t.part IN ('Lens', 'CompleteGlasses') WHERE x.decision_id = d.id AND x.allowed > 0)) THEN
              RAISE EXCEPTION 'An extra needs a lens' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NULL;
          END $$;
        CREATE CONSTRAINT TRIGGER require_lens AFTER INSERT ON app.claim_decision_lines DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (NEW.allowed > 0) EXECUTE FUNCTION app.require_lens();

        ---------------------------------------------------------------- the same rules where a benefit is used, set aside or shown
        CREATE OR REPLACE FUNCTION app.use_benefit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE f record; room record; v_units int; v_frames int; v_lenses int;
          BEGIN
            IF NEW.allowed = 0 THEN
              RETURN NULL;
            END IF;
            SELECT c.id AS claim_id, c.insurer_id, c.member_id, c.service_date, b.id AS benefit_id, b.code, l.quantity, least(l.unit_price, s.price, agreed.unit_cap) AS cap,
                b.counting, b.larger_id, parts.frames, parts.lenses INTO f
              FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_lines l ON l.id = NEW.line_id
              JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code JOIN app.plan_benefits b ON b.id = s.benefit_id
              LEFT JOIN LATERAL app.authorized_service(c.id, l.service_code, l.eye) agreed ON true CROSS JOIN LATERAL app.glasses_parts(s.part, s.category) parts
              WHERE d.id = NEW.decision_id;
            IF NOT FOUND THEN
              RETURN NULL; -- a service without a benefit
            END IF;
            IF f.counting = 'Pairs' AND NEW.insurer_pays = 0 THEN
              RETURN NULL; -- paid by the person alone, so nothing of the pair is used (ADR-036)
            END IF;
            -- One decision after the other for the same person, so two cannot both take what is left.
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(f.member_id::text || f.insurer_id::text, 6));
            v_units := CASE WHEN f.cap > 0 THEN ceil(NEW.allowed / f.cap) ELSE f.quantity + 1 END; -- part of a piece uses up a whole one
            v_frames := v_units * f.frames;
            v_lenses := v_units * f.lenses;
            SELECT * INTO room FROM app.benefit_room(f.member_id, f.benefit_id, f.service_date, NULL, false);
            IF v_units > f.quantity OR v_units > room.units_left OR v_frames > room.frames_left OR v_lenses > room.lenses_left OR NEW.insurer_pays > least(room.amount_left, room.larger_left) THEN
              RAISE EXCEPTION 'More than what is left of this benefit' USING ERRCODE = 'ZC006';
            END IF;
            INSERT INTO app.benefit_uses (id, insurer_id, member_id, benefit_id, benefit_code, service_date, units, amount, frames, lenses, larger_id, claim_id, decision_id, decision_line_id, created_at)
              VALUES (gen_random_uuid(), f.insurer_id, f.member_id, f.benefit_id, f.code, f.service_date, v_units, NEW.insurer_pays, v_frames, v_lenses, f.larger_id, f.claim_id, NEW.decision_id, NEW.id, now());
            RETURN NULL;
          END $$;
        CREATE OR REPLACE FUNCTION app.hold_benefit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE f record; room record; v_frames int; v_lenses int;
          BEGIN
            SELECT a.id AS authorization_id, a.insurer_id, a.member_id, a.treatment_date, e.plan_version_id, l.quantity, l.unit_price, s.price, s.member_percent, s.member_fixed,
                s.needs_authorization, b.id AS benefit_id, b.code, b.counting, b.larger_id, parts.frames, parts.lenses INTO STRICT f
              FROM app.authorization_decisions d JOIN app.authorizations a ON a.id = d.authorization_id JOIN app.enrollments e ON e.id = a.enrollment_id
              JOIN app.authorization_lines l ON l.id = NEW.line_id AND l.authorization_id = a.id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
              LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id CROSS JOIN LATERAL app.glasses_parts(s.part, s.category) parts WHERE d.id = NEW.decision_id;
            IF NEW.allowed = 0 THEN
              RETURN NULL;
            END IF;
            IF NOT f.needs_authorization OR NEW.unit_cap > least(f.unit_price, f.price) OR NEW.units > f.quantity OR NEW.units <> ceil(NEW.allowed / NEW.unit_cap)
                OR NEW.insurer_pays <> app.insurer_part(NEW.allowed, f.member_percent, f.member_fixed) THEN
              RAISE EXCEPTION 'More than the plan allows' USING ERRCODE = 'ZC003';
            END IF;
            IF f.counting = 'Pairs' AND NEW.insurer_pays = 0 THEN
              RETURN NULL; -- the insurer pays nothing, so nothing of the pair is used
            END IF;
            v_frames := NEW.units * f.frames;
            v_lenses := NEW.units * f.lenses;
            -- The same two locks as for a claim's decision, in the same order, so decisions about one person take turns.
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(f.member_id::text || f.insurer_id::text, 6));
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(f.member_id::text || f.plan_version_id::text, 4));
            SELECT * INTO room FROM app.benefit_room(f.member_id, f.benefit_id, f.treatment_date, NULL, false);
            IF NEW.units > room.units_left OR v_frames > room.frames_left OR v_lenses > room.lenses_left OR NEW.insurer_pays > least(room.amount_left, room.larger_left) THEN
              RAISE EXCEPTION 'More than what is left of this benefit' USING ERRCODE = 'ZC006';
            END IF;
            IF NEW.insurer_pays > app.yearly_left(f.member_id, f.plan_version_id, false) THEN
              RAISE EXCEPTION 'The yearly limit would be exceeded' USING ERRCODE = 'ZC002';
            END IF;
            INSERT INTO app.authorization_holds (id, authorization_id, decision_line_id, insurer_id, member_id, plan_version_id, benefit_id, benefit_code, service_date, units, amount, frames, lenses, larger_id, created_at)
              VALUES (gen_random_uuid(), f.authorization_id, NEW.id, f.insurer_id, f.member_id, f.plan_version_id, f.benefit_id, f.code, f.treatment_date, NEW.units, NEW.insurer_pays, v_frames, v_lenses, f.larger_id, now());
            RETURN NULL;
          END $$;
        CREATE OR REPLACE FUNCTION app.hint_claim(p_claim uuid) RETURNS jsonb LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT jsonb_build_object('id', c.id, 'clinic', o.display_name, 'day', c.service_date,
            'expected', COALESCE(sum(CASE WHEN s.is_covered AND (NOT s.needs_authorization OR agreed.line_id IS NOT NULL)
              THEN app.insurer_part(least(least(l.unit_price, s.price, agreed.unit_cap) * l.quantity, agreed.allowed), s.member_percent, s.member_fixed) ELSE 0 END), 0)::text,
            'items', COALESCE(jsonb_agg(jsonb_build_object('code', l.service_code, 'quantity', l.quantity, 'unitPrice', l.unit_price::text, 'planPrice', s.price::text, 'eye', l.eye, 'part', COALESCE(s.part, 'None'))
              ORDER BY l.position) FILTER (WHERE l.id IS NOT NULL), '[]'))
          FROM app.claims c JOIN app.organizations o ON o.id = c.provider_id JOIN app.enrollments e ON e.id = c.enrollment_id
          JOIN LATERAL (SELECT r.id FROM app.claim_revisions r WHERE r.claim_id = c.id AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1) r ON true
          LEFT JOIN app.claim_lines l ON l.revision_id = r.id
          LEFT JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
          LEFT JOIN LATERAL app.authorized_service(c.id, l.service_code, l.eye) agreed ON s.needs_authorization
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
                  'memberFixed', s.member_fixed::text, 'benefitId', s.benefit_id, 'unitsLeft', room.units_left, 'amountLeft', room.amount_left::text, 'framesLeft', room.frames_left, 'lensesLeft', room.lenses_left,
                  'largerId', room.larger_id, 'largerLeft', room.larger_left::text, 'part', s.part, 'eye', i.eye,
                  'authorizationMissing', s.needs_authorization AND agreed.line_id IS NULL, 'authorizedLine', agreed.line_id, 'authorizedUnits', agreed.units,
                  'authorizedCap', agreed.unit_cap::text, 'authorizedAmount', agreed.allowed::text))
                FROM (SELECT DISTINCT l.service_code, l.eye FROM app.claim_lines l WHERE l.revision_id = r.id) i JOIN app.plan_services s ON s.plan_version_id = v.id AND s.code = i.service_code
                  LEFT JOIN LATERAL app.benefit_room(c.member_id, s.benefit_id, c.service_date, c.id, false) room ON true
                  LEFT JOIN LATERAL app.authorized_service(c.id, s.code, i.eye) agreed ON s.needs_authorization), '[]'),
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
            member_fixed numeric, benefit_id uuid, units_left int, amount_left numeric, yearly_limit numeric, yearly_left numeric, needs_authorization boolean, part varchar, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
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
          WHERE app.has_contract_today(p_insurer) AND m.insurer_id = p_insurer AND m.member_number = p_number AND m.date_of_birth = p_born $$;
        DROP FUNCTION app.overview_services(uuid);
        CREATE FUNCTION app.overview_services(p_check uuid) RETURNS TABLE (code varchar, description varchar, category varchar, is_covered boolean, price numeric, member_percent numeric,
            member_fixed numeric, waiting_days int, benefit_id uuid, benefit varchar, exclusions varchar, units_left int, amount_left numeric, needs_authorization boolean, part varchar, asks_eye boolean, counting varchar, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, s.description, s.category, s.is_covered, s.price, s.member_percent, s.member_fixed, s.waiting_days, b.id, b.name, b.exclusions, room.units_left, room.amount_left, s.needs_authorization, s.part, s.asks_eye, b.counting, room.frames_left, room.lenses_left, room.larger_id, room.larger, room.larger_left
          FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
          LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id LEFT JOIN LATERAL app.benefit_room(e.member_id, b.id, k.service_date, NULL, true) room ON true
          WHERE k.id = p_check AND k.service_code IS NULL AND k.outcome = 'Covered' AND k.provider_id = app.current_org_id() AND k.checked_by = app.current_user_id()
            AND k.expires_at > now() AND app.has_contract_today(k.insurer_id) $$;
        DROP FUNCTION app.my_services();
        CREATE FUNCTION app.my_services() RETURNS TABLE (enrollment_id uuid, description varchar, is_covered boolean, member_percent numeric, waiting_days int, member_fixed numeric,
            category varchar, benefit varchar, amount_limit numeric, times int, every_months int, exclusions varchar, needs_authorization boolean, counting varchar, money_months int) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT e.id, s.description, s.is_covered, s.member_percent, s.waiting_days, s.member_fixed, s.category, b.name, b.amount_limit, b.times, b.every_months, b.exclusions, s.needs_authorization, b.counting, b.money_months
             FROM app.enrollments e JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id
             WHERE e.member_id IN (SELECT x.id FROM app.my_members() x) $$;
        DROP FUNCTION app.my_benefits();
        CREATE FUNCTION app.my_benefits() RETURNS TABLE (enrollment_id uuid, name varchar, amount_limit numeric, amount_left numeric, times int, every_months int, units_left int,
            free_again_on date, exclusions varchar, counting varchar, money_months int, is_larger boolean, frames_left int, lenses_left int, larger varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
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
          WHERE e.member_id IN (SELECT x.id FROM app.my_members() x) $$;
        DROP FUNCTION app.my_authorization_lines();
        CREATE FUNCTION app.my_authorization_lines() RETURNS TABLE (authorization_id uuid, description varchar, quantity int, units int, allowed numeric, member_pays numeric, eye varchar)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT l.authorization_id, l.description, l.quantity, dl.units, dl.allowed, dl.member_pays, l.eye
          FROM app.authorization_lines l JOIN app.my_authorizations() a ON a.id = l.authorization_id
          LEFT JOIN app.authorization_decisions d ON d.authorization_id = a.id AND a.state IN ('Approved', 'PartiallyApproved', 'Refused')
            AND d.round = (SELECT max(x.round) FROM app.authorization_decisions x WHERE x.authorization_id = a.id)
          LEFT JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id AND dl.line_id = l.id ORDER BY l.position $$;
        DROP FUNCTION app.my_claim_lines(uuid);
        CREATE FUNCTION app.my_claim_lines(p_claim uuid) RETURNS TABLE (description varchar, quantity int, amount numeric, eye varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT l.description, l.quantity, l.amount, l.eye FROM app.claim_lines l WHERE app.is_my_claim(p_claim) AND l.revision_id =
            (SELECT r.id FROM app.claim_revisions r WHERE r.claim_id = p_claim AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1) ORDER BY l.position $$;

        REVOKE ALL ON FUNCTION app.guard_benefit_rules(), app.glasses_parts(varchar, varchar), app.active_holds(uuid, uuid, boolean), app.limit_room(uuid, uuid, date, uuid, boolean),
          app.benefit_room(uuid, uuid, date, uuid, boolean), app.claim_benefits(uuid), app.authorization_room(uuid), app.eye_fits(varchar, varchar), app.authorized_service(uuid, varchar, varchar),
          app.claim_authorized(uuid), app.claim_eyes_missing(uuid), app.guard_eyes(), app.authorizable_services(uuid), app.require_lens(), app.coverage_facts(uuid, varchar, date, date, varchar),
          app.overview_services(uuid), app.my_services(), app.my_benefits(), app.my_authorization_lines(), app.my_claim_lines(uuid) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.claim_benefits(uuid), app.authorization_room(uuid), app.claim_authorized(uuid), app.claim_eyes_missing(uuid), app.authorizable_services(uuid),
          app.coverage_facts(uuid, varchar, date, date, varchar), app.overview_services(uuid), app.my_services(), app.my_benefits(), app.my_authorization_lines(), app.my_claim_lines(uuid) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
