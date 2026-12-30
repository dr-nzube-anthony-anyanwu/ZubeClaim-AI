using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// One visit, and several authorizations for one claim (ADR-037). Only the clinic reads a visit. One authorization still belongs to one claim.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261230150400_VisitSecurity")]
public sealed class VisitSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.visits ADD CONSTRAINT visits_rules CHECK (state IN ('Open', 'Sent', 'Closed') AND (referred_by IS NULL) = (referred_on IS NULL) AND (referred_on IS NULL OR referred_on <= service_date));
        ALTER TABLE app.visit_lines ADD CONSTRAINT visit_lines_rules CHECK (quantity BETWEEN 1 AND 1000 AND unit_price >= 0 AND amount = quantity * unit_price
          AND eye IN ('NotStated', 'Right', 'Left', 'Both', 'NotApplicable'));

        ---------------------------------------------------------------- which authorization belongs to which service
        -- The clinic's own choice counts if it is linked and fits. Without one, only a single fitting authorization counts: two are never guessed between.
        CREATE FUNCTION app.line_authorizations(p_line uuid) RETURNS TABLE (authorization_id uuid, line_id uuid, units int, unit_cap numeric, allowed numeric, is_chosen boolean)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT a.id, o.id, dl.units, dl.unit_cap, dl.allowed, a.id IS NOT DISTINCT FROM i.authorization_id
          FROM app.claim_lines i JOIN app.claim_revisions r ON r.id = i.revision_id JOIN app.claims c ON c.id = r.claim_id JOIN app.claim_authorizations k ON k.claim_id = c.id AND k.ended_at IS NULL
          JOIN app.authorizations a ON a.id = k.authorization_id AND a.provider_id = c.provider_id AND a.member_id = c.member_id AND a.enrollment_id = c.enrollment_id
            AND a.state IN ('Approved', 'PartiallyApproved') AND c.service_date BETWEEN a.valid_from AND a.valid_until
          JOIN app.authorization_decisions d ON d.authorization_id = a.id AND d.round = (SELECT max(x.round) FROM app.authorization_decisions x WHERE x.authorization_id = a.id)
          JOIN app.authorization_decision_lines dl ON dl.decision_id = d.id AND dl.allowed > 0 JOIN app.authorization_lines o ON o.id = dl.line_id AND o.service_code = i.service_code AND app.eye_fits(o.eye, i.eye)
          WHERE i.id = p_line $$;
        CREATE FUNCTION app.line_authorization(p_line uuid) RETURNS TABLE (authorization_id uuid, line_id uuid, units int, unit_cap numeric, allowed numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          WITH fits AS (SELECT * FROM app.line_authorizations(p_line))
          SELECT f.authorization_id, f.line_id, f.units, f.unit_cap, f.allowed FROM fits f WHERE f.is_chosen OR (SELECT count(*) = 1 FROM fits) $$;
        DROP FUNCTION app.claim_authorized(uuid);
        -- For the two sides of a claim: its services that need an authorization, and what was agreed.
        CREATE FUNCTION app.claim_authorized(p_claim uuid) RETURNS TABLE (claim_line_id uuid, code varchar, authorization_id uuid, choices int, line_id uuid, units int, unit_cap numeric, allowed numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT l.id, s.code, agreed.authorization_id, (SELECT count(*)::int FROM app.line_authorizations(l.id)), agreed.line_id, agreed.units, agreed.unit_cap, agreed.allowed
          FROM app.claims c JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.claim_revisions r ON r.claim_id = c.id JOIN app.claim_lines l ON l.revision_id = r.id
          JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.needs_authorization AND s.code = l.service_code LEFT JOIN LATERAL app.line_authorization(l.id) agreed ON true
          WHERE c.id = p_claim AND (c.provider_id = app.current_org_id() OR (c.insurer_id = app.current_org_id() AND c.state NOT IN ('Draft', 'Cancelled') AND r.submitted_at IS NOT NULL)) $$;
        CREATE OR REPLACE FUNCTION app.active_holds(p_member uuid, p_except uuid, p_only_effective boolean) RETURNS TABLE (insurer_id uuid, plan_version_id uuid, benefit_id uuid, benefit_code varchar,
            service_date date, units int, amount numeric, frames int, lenses int, larger_id uuid) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT h.insurer_id, h.plan_version_id, h.benefit_id, h.benefit_code, h.service_date, h.units, h.amount, h.frames, h.lenses, h.larger_id
          FROM app.authorization_holds h JOIN app.authorizations a ON a.id = h.authorization_id
          WHERE h.member_id = p_member AND h.released_at IS NULL AND (h.held_until IS NULL OR h.held_until >= app.today() OR h.kept_by IS NOT NULL)
            AND (NOT p_only_effective OR a.state IN ('Approved', 'PartiallyApproved'))
            AND NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.claim_id = p_except AND k.authorization_id = h.authorization_id AND k.ended_at IS NULL)
            AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
              WHERE d.claim_id = h.kept_by AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = d.claim_id)
                AND CASE WHEN p_only_effective THEN NOT d.needs_second_approval OR COALESCE(k.agreed, false) ELSE COALESCE(k.agreed, true) END) $$;
        CREATE OR REPLACE FUNCTION app.require_authorization() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE agreed record; used record;
          BEGIN
            IF NEW.allowed = 0 OR NOT EXISTS (SELECT FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id
                JOIN app.claim_lines l ON l.id = NEW.line_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code AND s.needs_authorization WHERE d.id = NEW.decision_id) THEN
              RETURN NULL;
            END IF;
            SELECT * INTO agreed FROM app.line_authorization(NEW.line_id);
            -- Several services may share one line of an authorization, such as right and left for both eyes, so they are added up.
            SELECT sum(x.allowed) AS allowed, sum(ceil(x.allowed / NULLIF(least(l.unit_price, agreed.unit_cap), 0))) AS units, bool_and(x.allowed <= l.quantity * least(l.unit_price, agreed.unit_cap)) AS fits INTO used
              FROM app.claim_decision_lines x JOIN app.claim_lines l ON l.id = x.line_id CROSS JOIN LATERAL app.line_authorization(l.id) same
              WHERE x.decision_id = NEW.decision_id AND x.allowed > 0 AND same.line_id = agreed.line_id;
            IF (used.allowed <= agreed.allowed AND used.units <= agreed.units AND used.fits) IS NOT TRUE THEN
              RAISE EXCEPTION 'More than what was authorized' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NULL;
          END $$;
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
              LEFT JOIN LATERAL app.line_authorization(l.id) agreed ON true CROSS JOIN LATERAL app.glasses_parts(s.part, s.category) parts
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
          LEFT JOIN LATERAL app.line_authorization(l.id) agreed ON s.needs_authorization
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
              -- One entry for each service of the claim, in the claim's order. Null when the plan does not know it.
              'services', COALESCE((SELECT jsonb_agg(CASE WHEN s.id IS NOT NULL THEN jsonb_build_object('code', s.code, 'isCovered', s.is_covered, 'price', s.price::text, 'memberPercent', s.member_percent, 'waitingDays', s.waiting_days,
                  'memberFixed', s.member_fixed::text, 'benefitId', s.benefit_id, 'unitsLeft', room.units_left, 'amountLeft', room.amount_left::text, 'framesLeft', room.frames_left, 'lensesLeft', room.lenses_left,
                  'largerId', room.larger_id, 'largerLeft', room.larger_left::text, 'part', s.part, 'eye', l.eye,
                  'authorizationMissing', s.needs_authorization AND agreed.line_id IS NULL, 'authorizedLine', agreed.line_id, 'authorizedUnits', agreed.units,
                  'authorizedCap', agreed.unit_cap::text, 'authorizedAmount', agreed.allowed::text) END ORDER BY l.position)
                FROM app.claim_lines l LEFT JOIN app.plan_services s ON s.plan_version_id = v.id AND s.code = l.service_code
                  LEFT JOIN LATERAL app.benefit_room(c.member_id, s.benefit_id, c.service_date, c.id, false) room ON true
                  LEFT JOIN LATERAL app.line_authorization(l.id) agreed ON s.needs_authorization WHERE l.revision_id = r.id), '[]'),
              'checking', EXISTS (SELECT FROM app.claim_checks h WHERE h.claim_id = c.id AND h.revision = k.revision AND h.state IN ('Waiting', 'Running')),
              'hints', COALESCE((SELECT jsonb_agg(jsonb_build_object('kind', h.kind, 'strength', h.strength, 'answered', EXISTS (SELECT FROM app.hint_reviews a WHERE a.hint_id = h.id))
                ORDER BY h.strength DESC, h.kind) FROM app.claim_hints h WHERE h.claim_id = c.id AND h.revision = k.revision), '[]'),
              'documents', COALESCE((SELECT jsonb_agg(jsonb_build_object('status', g.status, 'values', COALESCE((SELECT jsonb_agg(jsonb_build_object('name', x.name, 'status', x.status, 'value', x.value,
                  'code', x.code, 'quantity', x.quantity) ORDER BY x.position) FROM app.reading_values x WHERE x.document_id = d.id), '[]')) ORDER BY d.uploaded_at)
                FROM app.claim_documents d LEFT JOIN app.document_readings g ON g.document_id = d.id WHERE d.claim_id = c.id), '[]'));
          END $$;
        CREATE OR REPLACE FUNCTION app.guard_authorization_step() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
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
        CREATE OR REPLACE FUNCTION app.my_authorizations() RETURNS TABLE (id uuid, clinic varchar, insurer varchar, treatment_date date, state text, code varchar, valid_until date, note varchar, is_used boolean, requested_at timestamptz)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT a.id, p.display_name, i.display_name, a.treatment_date, CASE a.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE a.state END, a.code, a.valid_until,
            CASE WHEN a.state IN ('Approved', 'PartiallyApproved', 'Refused') THEN (SELECT d.note FROM app.authorization_decisions d WHERE d.authorization_id = a.id ORDER BY d.round DESC LIMIT 1) END,
            EXISTS (SELECT FROM app.claim_authorizations k JOIN app.claims c ON c.id = k.claim_id WHERE k.authorization_id = a.id AND k.ended_at IS NULL AND c.state NOT IN ('Draft', 'Cancelled')), a.created_at
          FROM app.authorizations a JOIN app.organizations p ON p.id = a.provider_id JOIN app.organizations i ON i.id = a.insurer_id
          WHERE a.member_id IN (SELECT x.id FROM app.my_members() x) ORDER BY a.created_at DESC LIMIT 200 $$;
        -- For the hint about the same bill twice: also claims that were already looked at. An old draft may be sent after a newer claim,
        -- and a clock can jump back, so the time of creation alone would miss them.
        CREATE OR REPLACE FUNCTION app.worker_facts(p_check uuid, p_lease uuid) RETURNS jsonb LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.claim_checks := app.worker_holds(p_check, p_lease); c app.claims;
          BEGIN
            SELECT * INTO c FROM app.claims x WHERE x.id = k.claim_id;
            RETURN jsonb_build_object('claim', app.hint_claim(c.id), 'limit', app.second_approval_above(c.insurer_id)::text,
              'memberNumber', (SELECT m.member_number FROM app.insured_members m WHERE m.id = c.member_id),
              'earlier', COALESCE((SELECT jsonb_agg(app.hint_claim(e.id) ORDER BY e.service_date, e.created_at) FROM (
                SELECT x.id, x.service_date, x.created_at FROM app.claims x WHERE x.insurer_id = c.insurer_id AND x.member_id = c.member_id AND x.id <> c.id
                  AND (x.created_at <= c.created_at OR EXISTS (SELECT FROM app.claim_checks o WHERE o.claim_id = x.id AND o.state = 'Done')) AND x.state NOT IN ('Draft', 'Cancelled', 'Denied')
                  AND x.service_date BETWEEN c.service_date - 30 AND c.service_date ORDER BY x.created_at DESC LIMIT 200) e), '[]'),
              'documents', COALESCE((SELECT jsonb_agg(jsonb_build_object('id', d.id, 'sha256', encode(d.sha256, 'hex')) ORDER BY d.uploaded_at)
                FROM app.claim_documents d WHERE d.claim_id = c.id AND d.scan = 'Clean' AND NOT EXISTS (SELECT FROM app.document_readings r WHERE r.document_id = d.id)), '[]'));
          END $$;
        -- A new check is ready at once, whatever a jumping clock says. The time to wait matters only after a failure.
        CREATE OR REPLACE FUNCTION app.add_check() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NEW.state IN ('Submitted', 'Resubmitted') THEN
              INSERT INTO app.claim_checks (id, claim_id, insurer_id, revision, state, attempts, not_before, created_at)
                VALUES (gen_random_uuid(), NEW.id, NEW.insurer_id, NEW.current_revision, 'Waiting', 0, 'epoch', now()) ON CONFLICT DO NOTHING;
            END IF;
            RETURN NULL;
          END $$;
        DROP FUNCTION app.authorized_service(uuid, varchar, varchar);
        DROP FUNCTION app.guard_authorization_use();

        ---------------------------------------------------------------- linking: only the clinic, only while the claim can change, only what fits
        CREATE FUNCTION app.guard_claim_authorization() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE c app.claims; a app.authorizations;
          BEGIN
            SELECT * INTO c FROM app.claims x WHERE x.id = NEW.claim_id FOR UPDATE;
            IF TG_OP = 'UPDATE' THEN
              IF OLD.ended_at IS NOT NULL OR NEW.ended_at IS NULL OR c.provider_id IS DISTINCT FROM app.current_org_id() OR c.state NOT IN ('Draft', 'NeedsInformation', 'Cancelled') THEN
                RAISE EXCEPTION 'This link cannot be changed' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            -- The lock makes "use it" and "cancel it" take turns.
            SELECT * INTO a FROM app.authorizations x WHERE x.id = NEW.authorization_id FOR SHARE;
            IF NEW.ended_at IS NOT NULL OR c.provider_id IS DISTINCT FROM app.current_org_id() OR c.state NOT IN ('Draft', 'NeedsInformation')
                OR (a.state IN ('Approved', 'PartiallyApproved') AND c.service_date BETWEEN a.valid_from AND a.valid_until
                  AND ROW (a.provider_id, a.insurer_id, a.member_id, a.enrollment_id) = ROW (c.provider_id, c.insurer_id, c.member_id, c.enrollment_id)) IS NOT TRUE THEN
              RAISE EXCEPTION 'This authorization does not fit the claim' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_link BEFORE INSERT OR UPDATE ON app.claim_authorizations FOR EACH ROW EXECUTE FUNCTION app.guard_claim_authorization();
        CREATE FUNCTION app.free_hold() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            UPDATE app.authorization_holds h SET kept_by = NULL WHERE h.kept_by = NEW.claim_id AND h.authorization_id = NEW.authorization_id AND h.released_at IS NULL;
            RETURN NULL;
          END $$;
        CREATE TRIGGER free_hold AFTER UPDATE OF ended_at ON app.claim_authorizations FOR EACH ROW EXECUTE FUNCTION app.free_hold();
        -- A claim that is sent in time keeps its holds until it is decided, and closes its visit. A cancelled one gives its authorizations back.
        CREATE OR REPLACE FUNCTION app.keep_hold() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NEW.state IN ('Submitted', 'Resubmitted') THEN
              UPDATE app.authorization_holds h SET kept_by = NEW.id WHERE h.released_at IS NULL AND h.held_until >= app.today()
                AND h.authorization_id IN (SELECT k.authorization_id FROM app.claim_authorizations k WHERE k.claim_id = NEW.id AND k.ended_at IS NULL);
              UPDATE app.visits v SET state = 'Sent', version = v.version + 1 WHERE v.id = NEW.visit_id AND v.state = 'Open';
            ELSIF NEW.state = 'Cancelled' THEN
              UPDATE app.claim_authorizations k SET ended_at = now() WHERE k.claim_id = NEW.id AND k.ended_at IS NULL;
            END IF;
            RETURN NULL;
          END $$;
        CREATE TRIGGER keep_hold AFTER UPDATE OF state ON app.claims FOR EACH ROW WHEN (NEW.state <> OLD.state AND NEW.state IN ('Submitted', 'Resubmitted', 'Cancelled')) EXECUTE FUNCTION app.keep_hold();

        ---------------------------------------------------------------- the visit
        CREATE FUNCTION app.visit_labels() RETURNS TABLE (visit_id uuid, insurer varchar, member_number varchar, plan_name varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT v.id, o.display_name, m.member_number, p.name FROM app.visits v JOIN app.organizations o ON o.id = v.insurer_id JOIN app.insured_members m ON m.id = v.member_id
          JOIN app.enrollments e ON e.id = v.enrollment_id JOIN app.plan_versions pv ON pv.id = e.plan_version_id JOIN app.plans p ON p.id = pv.plan_id WHERE v.provider_id = app.current_org_id() $$;
        -- What the clinic may choose from. No prices and nothing about what is left (ADR-034).
        CREATE FUNCTION app.visit_services(p_visit uuid) RETURNS TABLE (code varchar, description varchar, category varchar, is_covered boolean, needs_authorization boolean, asks_eye boolean)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, s.description, s.category, s.is_covered, s.needs_authorization, s.asks_eye FROM app.visits v JOIN app.enrollments e ON e.id = v.enrollment_id
          JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id WHERE v.id = p_visit AND v.provider_id = app.current_org_id() $$;
        CREATE FUNCTION app.visit_coverage(p_visit uuid)
          RETURNS TABLE (contract_starts_on date, contract_ends_on date, enrollment_id uuid, enrolled_from date, enrolled_to date,
            first_enrolled_on date, plan_name varchar, plan_starts_on date, plan_ends_on date, is_covered boolean, price numeric, member_percent numeric, waiting_days int,
            member_fixed numeric, benefit_id uuid, units_left int, amount_left numeric, yearly_limit numeric, yearly_left numeric, needs_authorization boolean, part varchar, frames_left int, lenses_left int, larger_id uuid, larger varchar, larger_left numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT f.* FROM app.visits v JOIN app.insured_members m ON m.id = v.member_id CROSS JOIN LATERAL app.coverage_facts(v.insurer_id, m.member_number, m.date_of_birth, v.service_date, NULL) f
          WHERE v.id = p_visit AND v.provider_id = app.current_org_id() AND v.state = 'Open' $$;
        CREATE FUNCTION app.guard_visit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NEW.version <> OLD.version + 1 OR OLD.state <> 'Open' OR OLD.provider_id IS DISTINCT FROM app.current_org_id() THEN
              RAISE EXCEPTION 'This visit cannot change' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.state = 'Sent' THEN
              IF NOT EXISTS (SELECT FROM app.claims c WHERE c.visit_id = NEW.id AND c.state NOT IN ('Draft', 'Cancelled')) THEN
                RAISE EXCEPTION 'The claim was not sent' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            IF app.today() > OLD.service_date + 14 OR (NEW.eligibility_check_id <> OLD.eligibility_check_id AND NOT EXISTS (SELECT FROM app.claimable_check(NEW.eligibility_check_id) k
                WHERE k.enrollment_id = OLD.enrollment_id AND k.service_date = OLD.service_date))
              OR (NEW.state = 'Closed' AND (EXISTS (SELECT FROM app.claims c WHERE c.visit_id = NEW.id AND c.state <> 'Cancelled')
                OR EXISTS (SELECT FROM app.authorizations a WHERE a.visit_id = NEW.id AND a.state NOT IN ('Refused', 'Cancelled')
                  AND NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = a.id AND k.ended_at IS NULL)))) THEN
              RAISE EXCEPTION 'This visit cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_visit BEFORE UPDATE ON app.visits FOR EACH ROW EXECUTE FUNCTION app.guard_visit();
        CREATE FUNCTION app.guard_visit_line() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE line app.visit_lines := CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
          BEGIN
            IF NOT EXISTS (SELECT FROM app.visits v WHERE v.id = line.visit_id AND v.provider_id = app.current_org_id() AND v.state = 'Open' AND app.today() <= v.service_date + 14)
              OR (TG_OP = 'INSERT' AND NOT EXISTS (SELECT FROM app.visit_services(line.visit_id) s WHERE s.code = line.service_code AND s.description = line.description
                AND (NOT s.asks_eye OR line.eye IN ('Right', 'Left', 'Both')))) THEN
              RAISE EXCEPTION 'This visit cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN line;
          END $$;
        CREATE TRIGGER guard_visit_line BEFORE INSERT OR DELETE ON app.visit_lines FOR EACH ROW EXECUTE FUNCTION app.guard_visit_line();
        -- A request or a claim can name only an open visit of the same clinic, person and day.
        CREATE FUNCTION app.guard_from_visit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NOT EXISTS (SELECT FROM app.visits v WHERE v.id = NEW.visit_id AND v.state = 'Open' AND v.provider_id = NEW.provider_id AND v.enrollment_id = NEW.enrollment_id
                AND v.service_date = (CASE WHEN TG_TABLE_NAME = 'claims' THEN to_jsonb(NEW) ->> 'service_date' ELSE to_jsonb(NEW) ->> 'treatment_date' END)::date FOR SHARE) THEN
              RAISE EXCEPTION 'This does not belong to the visit' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_from_visit BEFORE INSERT ON app.claims FOR EACH ROW WHEN (NEW.visit_id IS NOT NULL) EXECUTE FUNCTION app.guard_from_visit();
        CREATE TRIGGER guard_from_visit BEFORE INSERT ON app.authorizations FOR EACH ROW WHEN (NEW.visit_id IS NOT NULL) EXECUTE FUNCTION app.guard_from_visit();

        ---------------------------------------------------------------- who may do what
        ALTER TABLE app.visits ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.visit_lines ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_authorizations ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.visits, app.visit_lines, app.claim_authorizations TO zubeclaim_app;
        GRANT DELETE ON app.visit_lines TO zubeclaim_app;
        GRANT UPDATE (eligibility_check_id, state, referred_by, referred_on, version) ON app.visits TO zubeclaim_app;
        GRANT UPDATE (ended_at) ON app.claim_authorizations TO zubeclaim_app;
        CREATE POLICY read_visits ON app.visits FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()));
        CREATE POLICY open_visits ON app.visits FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id()) AND created_by = (SELECT app.current_user_id())
          AND state = 'Open' AND version = 1 AND referred_by IS NULL AND service_date >= (SELECT app.today()) - 14
          AND EXISTS (SELECT FROM app.claimable_check(eligibility_check_id) k WHERE k.insurer_id = visits.insurer_id AND k.member_id = visits.member_id
            AND k.enrollment_id = visits.enrollment_id AND k.service_date = visits.service_date));
        CREATE POLICY change_visits ON app.visits FOR UPDATE TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()));
        CREATE POLICY read_visit_lines ON app.visit_lines FOR SELECT TO zubeclaim_app USING (visit_id IN (SELECT v.id FROM app.visits v));
        CREATE POLICY add_visit_lines ON app.visit_lines FOR INSERT TO zubeclaim_app WITH CHECK (visit_id IN (SELECT v.id FROM app.visits v));
        CREATE POLICY remove_visit_lines ON app.visit_lines FOR DELETE TO zubeclaim_app USING (visit_id IN (SELECT v.id FROM app.visits v));
        -- Whoever sees the claim sees its links.
        CREATE POLICY read_links ON app.claim_authorizations FOR SELECT TO zubeclaim_app USING (claim_id IN (SELECT c.id FROM app.claims c));
        CREATE POLICY add_links ON app.claim_authorizations FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.claims c WHERE c.id = claim_id AND c.provider_id = (SELECT app.current_org_id())));
        CREATE POLICY end_links ON app.claim_authorizations FOR UPDATE TO zubeclaim_app USING (EXISTS (SELECT FROM app.claims c WHERE c.id = claim_id AND c.provider_id = (SELECT app.current_org_id())));
        REVOKE ALL ON FUNCTION app.line_authorizations(uuid), app.line_authorization(uuid), app.claim_authorized(uuid), app.guard_claim_authorization(), app.free_hold(), app.visit_labels(), app.visit_services(uuid),
          app.visit_coverage(uuid), app.guard_visit(), app.guard_visit_line(), app.guard_from_visit() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.claim_authorized(uuid), app.visit_labels(), app.visit_services(uuid), app.visit_coverage(uuid) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
