using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Hints, readings and the background worker (ADR-027, ADR-028). The worker's account has no rights on any table.
/// It can only call the worker_ functions, and none of them can change a claim, a decision or a payment.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229034739_IntelligenceSecurity")]
public sealed class IntelligenceSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.claim_checks ADD CONSTRAINT claim_checks_shape CHECK (state IN ('Waiting', 'Running', 'Done', 'Failed') AND attempts BETWEEN 0 AND 5
          AND (state = 'Running') = (lease IS NOT NULL) AND (lease IS NULL) = (lease_until IS NULL) AND (state IN ('Done', 'Failed')) = (finished_at IS NOT NULL));
        ALTER TABLE app.claim_hints ADD CONSTRAINT claim_hints_shape CHECK (strength IN ('Notice', 'Strong') AND kind IN ('SameBillTwice', 'SimilarBill',
          'PriceFarAbovePlan', 'ManyVisits', 'JustBelowSecondApproval', 'SplitBill', 'DocumentDiffers', 'DocumentNotReadable', 'UnusualPattern')
          AND (kind <> 'UnusualPattern' OR strength = 'Notice')); -- the learned model may never stop a decision
        ALTER TABLE app.document_readings ADD CONSTRAINT document_readings_shape CHECK (pages BETWEEN 0 AND 50
          AND status IN ('Read', 'NothingFound', 'Unreadable', 'Locked', 'TooManyPages', 'TooLarge', 'TookTooLong'));
        ALTER TABLE app.reading_values ADD CONSTRAINT reading_values_shape CHECK (name IN ('ClinicName', 'MemberNumber', 'ServiceDate', 'Total', 'Item')
          AND status IN ('Found', 'NotFound', 'Unclear') AND (confidence IS NULL OR confidence BETWEEN 0 AND 1)
          -- A value without its page and exact words is not accepted.
          AND ((status = 'Found') = (value IS NOT NULL AND page IS NOT NULL AND quote IS NOT NULL AND confidence IS NOT NULL)));

        ALTER TABLE app.claim_checks ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_hints ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.hint_reviews ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.document_readings ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.reading_values ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.reading_corrections ENABLE ROW LEVEL SECURITY;

        ---------------------------------------------------------------- the work list
        -- Created in the same transaction as the submission, so no submitted claim is forgotten.
        CREATE FUNCTION app.add_check() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NEW.state IN ('Submitted', 'Resubmitted') THEN
              INSERT INTO app.claim_checks (id, claim_id, insurer_id, revision, state, attempts, not_before, created_at)
                VALUES (gen_random_uuid(), NEW.id, NEW.insurer_id, NEW.current_revision, 'Waiting', 0, now(), now()) ON CONFLICT DO NOTHING;
            END IF;
            RETURN NULL;
          END $$;
        CREATE TRIGGER add_check_first AFTER INSERT ON app.claims FOR EACH ROW EXECUTE FUNCTION app.add_check();
        CREATE TRIGGER add_check_again AFTER UPDATE OF state ON app.claims FOR EACH ROW WHEN (NEW.state <> OLD.state) EXECUTE FUNCTION app.add_check();

        ---------------------------------------------------------------- the worker's five functions
        -- Takes one piece of work for five minutes. A crashed worker's work becomes free again when its time runs out.
        CREATE FUNCTION app.worker_take(p_claim uuid) RETURNS TABLE (check_id uuid, lease uuid) LANGUAGE sql SECURITY DEFINER SET search_path = '' AS $$
          UPDATE app.claim_checks k SET state = CASE WHEN k.attempts >= 5 THEN 'Failed' ELSE 'Running' END, attempts = least(k.attempts + 1, 5),
            lease = CASE WHEN k.attempts >= 5 THEN NULL ELSE gen_random_uuid() END, lease_until = CASE WHEN k.attempts >= 5 THEN NULL ELSE now() + interval '5 minutes' END,
            finished_at = CASE WHEN k.attempts >= 5 THEN now() END
          WHERE k.id = (SELECT w.id FROM app.claim_checks w
            WHERE ((w.state = 'Waiting' AND w.not_before <= now()) OR (w.state = 'Running' AND w.lease_until < now())) AND (p_claim IS NULL OR w.claim_id = p_claim)
            ORDER BY w.not_before, w.created_at LIMIT 1 FOR UPDATE SKIP LOCKED)
          RETURNING k.id, k.lease $$;
        CREATE FUNCTION app.worker_holds(p_check uuid, p_lease uuid) RETURNS app.claim_checks LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.claim_checks;
          BEGIN
            SELECT * INTO k FROM app.claim_checks c WHERE c.id = p_check AND c.state = 'Running' AND c.lease = p_lease AND c.lease_until > now() FOR UPDATE;
            IF NOT FOUND THEN
              RAISE EXCEPTION 'This work belongs to someone else now' USING ERRCODE = 'ZC003';
            END IF;
            RETURN k;
          END $$;

        CREATE FUNCTION app.hint_claim(p_claim uuid) RETURNS jsonb LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT jsonb_build_object('id', c.id, 'clinic', o.display_name, 'day', c.service_date,
            'expected', COALESCE(sum(CASE WHEN s.is_covered THEN round(least(l.unit_price, s.price) * l.quantity * (100 - s.member_percent) / 100, 2) ELSE 0 END), 0)::text,
            'items', COALESCE(jsonb_agg(jsonb_build_object('code', l.service_code, 'quantity', l.quantity, 'unitPrice', l.unit_price::text, 'planPrice', s.price::text)
              ORDER BY l.position) FILTER (WHERE l.id IS NOT NULL), '[]'))
          FROM app.claims c JOIN app.organizations o ON o.id = c.provider_id JOIN app.enrollments e ON e.id = c.enrollment_id
          JOIN LATERAL (SELECT r.id FROM app.claim_revisions r WHERE r.claim_id = c.id AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1) r ON true
          LEFT JOIN app.claim_lines l ON l.revision_id = r.id
          LEFT JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id AND s.code = l.service_code
          WHERE c.id = p_claim GROUP BY c.id, o.display_name, c.service_date $$;

        -- Everything needed to look at one claim. Earlier claims come only from the same insurer and the same member.
        CREATE FUNCTION app.worker_facts(p_check uuid, p_lease uuid) RETURNS jsonb LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.claim_checks := app.worker_holds(p_check, p_lease); c app.claims;
          BEGIN
            SELECT * INTO c FROM app.claims x WHERE x.id = k.claim_id;
            RETURN jsonb_build_object('claim', app.hint_claim(c.id), 'limit', app.second_approval_above(c.insurer_id)::text,
              'memberNumber', (SELECT m.member_number FROM app.insured_members m WHERE m.id = c.member_id),
              'earlier', COALESCE((SELECT jsonb_agg(app.hint_claim(e.id) ORDER BY e.service_date, e.created_at) FROM (
                SELECT x.id, x.service_date, x.created_at FROM app.claims x WHERE x.insurer_id = c.insurer_id AND x.member_id = c.member_id AND x.id <> c.id
                  AND x.created_at <= c.created_at AND x.state NOT IN ('Draft', 'Cancelled', 'Denied')
                  AND x.service_date BETWEEN c.service_date - 30 AND c.service_date ORDER BY x.created_at DESC LIMIT 200) e), '[]'),
              'documents', COALESCE((SELECT jsonb_agg(jsonb_build_object('id', d.id, 'sha256', encode(d.sha256, 'hex')) ORDER BY d.uploaded_at)
                FROM app.claim_documents d WHERE d.claim_id = c.id AND d.scan = 'Clean' AND NOT EXISTS (SELECT FROM app.document_readings r WHERE r.document_id = d.id)), '[]'));
          END $$;

        CREATE FUNCTION app.worker_save_hints(p_check uuid, p_lease uuid, p_version varchar, p_hints jsonb) RETURNS void
          LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.claim_checks := app.worker_holds(p_check, p_lease);
          BEGIN
            INSERT INTO app.claim_hints (id, claim_id, insurer_id, revision, kind, strength, detail, related_claim_id, rule_version, created_at)
              SELECT gen_random_uuid(), k.claim_id, k.insurer_id, k.revision, h.kind, h.strength, h.detail,
                (SELECT x.id FROM app.claims x WHERE x.id = h.related AND x.insurer_id = k.insurer_id), p_version, now()
              FROM jsonb_to_recordset(p_hints) AS h (kind varchar, strength varchar, detail varchar, related uuid)
              -- A second document may show something more serious. An answered hint stays as it was answered.
              ON CONFLICT (claim_id, revision, kind) DO UPDATE SET strength = 'Strong', detail = EXCLUDED.detail
                WHERE claim_hints.strength = 'Notice' AND EXCLUDED.strength = 'Strong' AND NOT EXISTS (SELECT FROM app.hint_reviews a WHERE a.hint_id = claim_hints.id);
          END $$;

        CREATE FUNCTION app.worker_save_reading(p_check uuid, p_lease uuid, p_document uuid, p_reading jsonb) RETURNS void
          LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.claim_checks := app.worker_holds(p_check, p_lease);
          BEGIN
            IF NOT EXISTS (SELECT FROM app.claim_documents d WHERE d.id = p_document AND d.claim_id = k.claim_id AND d.scan = 'Clean') THEN
              RAISE EXCEPTION 'This document does not belong to the work' USING ERRCODE = 'ZC003';
            END IF;
            INSERT INTO app.document_readings (document_id, claim_id, insurer_id, status, pages, used_ocr, reader_version, read_at)
              VALUES (p_document, k.claim_id, k.insurer_id, p_reading ->> 'status', (p_reading ->> 'pages')::int, (p_reading ->> 'usedOcr')::boolean, p_reading ->> 'readerVersion', now())
              ON CONFLICT DO NOTHING;
            IF FOUND THEN
              INSERT INTO app.reading_values (id, document_id, position, name, status, value, code, quantity, page, quote, confidence)
                SELECT gen_random_uuid(), p_document, v.position, v.name, v.status, v.value, v.code, v.quantity, v.page, v.quote, v.confidence
                FROM jsonb_to_recordset(p_reading -> 'values') AS v (position int, name varchar, status varchar, value varchar, code varchar, quantity int, page int,
                  quote varchar, confidence double precision);
            END IF;
            UPDATE app.claim_checks c SET lease_until = now() + interval '5 minutes' WHERE c.id = k.id;
          END $$;

        -- Done; Later (the reading service is off, which is nobody's mistake and does not count); or Error (waits longer each time).
        CREATE FUNCTION app.worker_finish(p_check uuid, p_lease uuid, p_outcome text) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.claim_checks := app.worker_holds(p_check, p_lease);
          BEGIN
            IF p_outcome NOT IN ('Done', 'Later', 'Error') THEN
              RAISE EXCEPTION 'Unknown outcome' USING ERRCODE = 'ZC003';
            END IF;
            UPDATE app.claim_checks c SET lease = NULL, lease_until = NULL,
              state = CASE WHEN p_outcome = 'Done' THEN 'Done' WHEN p_outcome = 'Error' AND k.attempts >= 5 THEN 'Failed' ELSE 'Waiting' END,
              attempts = CASE WHEN p_outcome = 'Later' THEN greatest(k.attempts - 1, 0) ELSE k.attempts END,
              not_before = now() + CASE p_outcome WHEN 'Later' THEN interval '1 minute' ELSE interval '30 seconds' * power(2, k.attempts) END,
              finished_at = CASE WHEN p_outcome = 'Done' OR (p_outcome = 'Error' AND k.attempts >= 5) THEN now() END
            WHERE c.id = k.id;
          END $$;

        ---------------------------------------------------------------- people: the insurer's reviewers and auditors
        CREATE FUNCTION app.reads_hints() RETURNS boolean LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT COALESCE(app.current_staff_role() IN ('ClaimsReviewer', 'Auditor'), false) $$;
        GRANT SELECT ON app.claim_checks, app.claim_hints, app.document_readings, app.reading_values TO zubeclaim_app;
        GRANT SELECT, INSERT ON app.hint_reviews, app.reading_corrections TO zubeclaim_app;
        CREATE POLICY read_checks ON app.claim_checks FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.reads_hints()));
        CREATE POLICY read_hints ON app.claim_hints FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.reads_hints()));
        CREATE POLICY read_reviews ON app.hint_reviews FOR SELECT TO zubeclaim_app USING (hint_id IN (SELECT h.id FROM app.claim_hints h));
        CREATE POLICY add_reviews ON app.hint_reviews FOR INSERT TO zubeclaim_app WITH CHECK (by = (SELECT app.current_user_id())
          AND EXISTS (SELECT FROM app.claim_hints h JOIN app.claims c ON c.id = h.claim_id
            WHERE h.id = hint_id AND c.state = 'UnderReview' AND c.assigned_to = (SELECT app.current_user_id()) AND app.may_decide(c.id)));
        -- Words from documents can be medical: reviewers only, like the documents themselves.
        CREATE POLICY read_readings ON app.document_readings FOR SELECT TO zubeclaim_app USING (
          insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'ClaimsReviewer');
        CREATE POLICY read_values ON app.reading_values FOR SELECT TO zubeclaim_app USING (document_id IN (SELECT r.document_id FROM app.document_readings r));
        CREATE POLICY read_corrections ON app.reading_corrections FOR SELECT TO zubeclaim_app USING (value_id IN (SELECT v.id FROM app.reading_values v));
        CREATE POLICY add_corrections ON app.reading_corrections FOR INSERT TO zubeclaim_app WITH CHECK (by = (SELECT app.current_user_id())
          AND EXISTS (SELECT FROM app.reading_values v JOIN app.document_readings r ON r.document_id = v.document_id JOIN app.claims c ON c.id = r.claim_id
            WHERE v.id = value_id AND c.state = 'UnderReview' AND c.assigned_to = (SELECT app.current_user_id())));

        CREATE FUNCTION app.retry_check(p_claim uuid) RETURNS boolean LANGUAGE sql SECURITY DEFINER SET search_path = '' AS $$
          WITH again AS (UPDATE app.claim_checks k SET state = 'Waiting', attempts = 0, not_before = now(), finished_at = NULL
            WHERE k.claim_id = p_claim AND k.state = 'Failed' AND k.insurer_id = app.current_org_id() AND app.current_staff_role() = 'ClaimsReviewer' RETURNING 1)
          SELECT EXISTS (SELECT FROM again) $$;

        -- A strong hint needs a person's answer before the claim is decided. The answer itself is free.
        CREATE FUNCTION app.need_hint_answers() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF EXISTS (SELECT FROM app.claim_hints h JOIN app.claim_revisions r ON r.id = NEW.revision_id AND r.claim_id = h.claim_id AND r.number = h.revision
                WHERE h.claim_id = NEW.claim_id AND h.strength = 'Strong' AND NOT EXISTS (SELECT FROM app.hint_reviews a WHERE a.hint_id = h.id)) THEN
              RAISE EXCEPTION 'A strong hint has no answer yet' USING ERRCODE = 'ZC005';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER need_hint_answers BEFORE INSERT ON app.claim_decisions FOR EACH ROW EXECUTE FUNCTION app.need_hint_answers();

        REVOKE ALL ON FUNCTION app.add_check(), app.worker_take(uuid), app.worker_holds(uuid, uuid), app.hint_claim(uuid), app.worker_facts(uuid, uuid),
          app.worker_save_hints(uuid, uuid, varchar, jsonb), app.worker_save_reading(uuid, uuid, uuid, jsonb), app.worker_finish(uuid, uuid, text),
          app.reads_hints(), app.retry_check(uuid), app.need_hint_answers() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.reads_hints(), app.retry_check(uuid) TO zubeclaim_app;
        GRANT USAGE ON SCHEMA app TO zubeclaim_worker;
        GRANT EXECUTE ON FUNCTION app.worker_take(uuid), app.worker_facts(uuid, uuid), app.worker_save_hints(uuid, uuid, varchar, jsonb),
          app.worker_save_reading(uuid, uuid, uuid, jsonb), app.worker_finish(uuid, uuid, text) TO zubeclaim_worker;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
