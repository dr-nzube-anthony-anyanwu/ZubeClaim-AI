using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Summaries and the limits on language models (ADR-029, ADR-030). The assistants use the worker's account, which still has
/// no rights on any table. Money is reserved here before a call, so the limits hold even when our program has a mistake.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229091100_AssistantSecurity")]
public sealed class AssistantSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.summary_jobs ADD CONSTRAINT summary_jobs_shape CHECK (state IN ('Waiting', 'Running', 'Done', 'Failed') AND attempts BETWEEN 0 AND 3
          AND (state = 'Running') = (lease IS NOT NULL) AND (lease IS NULL) = (lease_until IS NULL) AND (state IN ('Done', 'Failed')) = (finished_at IS NOT NULL));
        ALTER TABLE app.claim_summaries ADD CONSTRAINT claim_summaries_shape CHECK (jsonb_typeof(facts) = 'array' AND jsonb_typeof(sentences) = 'array'
          AND cost_usd >= 0 AND (model IS NULL) = (why_built_in IS NOT NULL)); -- either a model wrote it, or it says why not
        ALTER TABLE app.model_calls ADD CONSTRAINT model_calls_shape CHECK (reserved_usd >= 0 AND (cost_usd IS NULL OR cost_usd >= 0) AND route IN ('Light', 'Normal', 'Hard')
          AND outcome IN ('Sent', 'Used', 'Rejected', 'Failed'));

        -- One row. The API cannot change it; the owner does, with scripts/ai-limits.sh.
        CREATE TABLE app.model_limits (only_row boolean PRIMARY KEY DEFAULT true CHECK (only_row), calls_per_day int NOT NULL CHECK (calls_per_day >= 0),
          usd_per_day numeric(12, 8) NOT NULL CHECK (usd_per_day >= 0), usd_in_total numeric(12, 8) NOT NULL CHECK (usd_in_total >= 0));
        INSERT INTO app.model_limits VALUES (true, 40, 0.05, 0.20);

        ALTER TABLE app.summary_jobs ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_summaries ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.model_calls ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.model_limits ENABLE ROW LEVEL SECURITY;

        ---------------------------------------------------------------- people: reviewers ask, reviewers and auditors read
        GRANT SELECT (id, claim_id, insurer_id, revision, requested_by, state, attempts, not_before, created_at, finished_at) ON app.summary_jobs TO zubeclaim_app;
        GRANT INSERT ON app.summary_jobs TO zubeclaim_app;
        GRANT SELECT ON app.claim_summaries TO zubeclaim_app;
        CREATE POLICY read_jobs ON app.summary_jobs FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.reads_hints()));
        CREATE POLICY ask_summary ON app.summary_jobs FOR INSERT TO zubeclaim_app WITH CHECK (
          insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'ClaimsReviewer' AND requested_by = (SELECT app.current_user_id())
          AND state = 'Waiting' AND attempts = 0 AND checkpoint IS NULL
          AND EXISTS (SELECT FROM app.claims c JOIN app.insured_members m ON m.id = c.member_id WHERE c.id = claim_id AND c.insurer_id = summary_jobs.insurer_id
            AND c.current_revision = revision AND m.user_id IS DISTINCT FROM (SELECT app.current_user_id())
            AND EXISTS (SELECT FROM app.claim_revisions r WHERE r.claim_id = c.id AND r.number = revision AND r.submitted_at IS NOT NULL)));
        CREATE POLICY read_summaries ON app.claim_summaries FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.reads_hints()));

        ---------------------------------------------------------------- the worker
        CREATE FUNCTION app.worker_take_summary(p_claim uuid) RETURNS TABLE (job_id uuid, lease uuid, checkpoint_id varchar, checkpoint text)
          LANGUAGE sql SECURITY DEFINER SET search_path = '' AS $$
          UPDATE app.summary_jobs k SET state = CASE WHEN k.attempts >= 3 THEN 'Failed' ELSE 'Running' END, attempts = least(k.attempts + 1, 3),
            lease = CASE WHEN k.attempts >= 3 THEN NULL ELSE gen_random_uuid() END, lease_until = CASE WHEN k.attempts >= 3 THEN NULL ELSE now() + interval '3 minutes' END,
            finished_at = CASE WHEN k.attempts >= 3 THEN now() END
          WHERE k.id = (SELECT w.id FROM app.summary_jobs w
            WHERE ((w.state = 'Waiting' AND w.not_before <= now()) OR (w.state = 'Running' AND w.lease_until < now())) AND (p_claim IS NULL OR w.claim_id = p_claim)
            ORDER BY w.created_at LIMIT 1 FOR UPDATE SKIP LOCKED)
          RETURNING k.id, k.lease, k.checkpoint_id, k.checkpoint::text $$;
        CREATE FUNCTION app.worker_holds_summary(p_job uuid, p_lease uuid) RETURNS app.summary_jobs LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.summary_jobs;
          BEGIN
            SELECT * INTO k FROM app.summary_jobs j WHERE j.id = p_job AND j.state = 'Running' AND j.lease = p_lease AND j.lease_until > now() FOR UPDATE;
            IF NOT FOUND THEN
              RAISE EXCEPTION 'This work belongs to someone else now' USING ERRCODE = 'ZC003';
            END IF;
            RETURN k;
          END $$;

        -- What the rules need. Names stay inside our program: SummaryCase drops them before any sentence is made.
        CREATE FUNCTION app.worker_summary_facts(p_job uuid, p_lease uuid) RETURNS jsonb LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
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
              'services', COALESCE((SELECT jsonb_agg(jsonb_build_object('code', s.code, 'isCovered', s.is_covered, 'price', s.price::text, 'memberPercent', s.member_percent, 'waitingDays', s.waiting_days))
                FROM app.plan_services s WHERE s.plan_version_id = v.id AND s.code IN (SELECT l.service_code FROM app.claim_lines l WHERE l.revision_id = r.id)), '[]'),
              'checking', EXISTS (SELECT FROM app.claim_checks h WHERE h.claim_id = c.id AND h.revision = k.revision AND h.state IN ('Waiting', 'Running')),
              'hints', COALESCE((SELECT jsonb_agg(jsonb_build_object('kind', h.kind, 'strength', h.strength, 'answered', EXISTS (SELECT FROM app.hint_reviews a WHERE a.hint_id = h.id))
                ORDER BY h.strength DESC, h.kind) FROM app.claim_hints h WHERE h.claim_id = c.id AND h.revision = k.revision), '[]'),
              'documents', COALESCE((SELECT jsonb_agg(jsonb_build_object('status', g.status, 'values', COALESCE((SELECT jsonb_agg(jsonb_build_object('name', x.name, 'status', x.status, 'value', x.value,
                  'code', x.code, 'quantity', x.quantity) ORDER BY x.position) FROM app.reading_values x WHERE x.document_id = d.id), '[]')) ORDER BY d.uploaded_at)
                FROM app.claim_documents d LEFT JOIN app.document_readings g ON g.document_id = d.id WHERE d.claim_id = c.id), '[]'));
          END $$;

        CREATE FUNCTION app.worker_save_checkpoint(p_job uuid, p_lease uuid, p_id varchar, p_checkpoint jsonb) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.summary_jobs := app.worker_holds_summary(p_job, p_lease);
          BEGIN
            UPDATE app.summary_jobs j SET checkpoint_id = p_id, checkpoint = p_checkpoint WHERE j.id = k.id;
          END $$;
        CREATE FUNCTION app.worker_save_summary(p_job uuid, p_lease uuid, p_summary jsonb) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.summary_jobs := app.worker_holds_summary(p_job, p_lease);
          BEGIN
            INSERT INTO app.claim_summaries (job_id, claim_id, insurer_id, revision, prompt_version, route, model, provider, why_built_in, facts, sentences, cost_usd, milliseconds, created_at)
              VALUES (k.id, k.claim_id, k.insurer_id, k.revision, p_summary ->> 'promptVersion', p_summary ->> 'route', p_summary ->> 'model', p_summary ->> 'provider',
                p_summary ->> 'whyBuiltIn', p_summary -> 'facts', p_summary -> 'sentences', (p_summary ->> 'costUsd')::numeric, (p_summary ->> 'milliseconds')::int, now());
            UPDATE app.summary_jobs j SET state = 'Done', lease = NULL, lease_until = NULL, checkpoint = NULL, checkpoint_id = NULL, finished_at = now() WHERE j.id = k.id;
          END $$;
        CREATE FUNCTION app.worker_fail_summary(p_job uuid, p_lease uuid) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE k app.summary_jobs := app.worker_holds_summary(p_job, p_lease);
          BEGIN
            UPDATE app.summary_jobs j SET lease = NULL, lease_until = NULL, state = CASE WHEN k.attempts >= 3 THEN 'Failed' ELSE 'Waiting' END,
              not_before = now() + interval '10 seconds' * k.attempts, finished_at = CASE WHEN k.attempts >= 3 THEN now() END WHERE j.id = k.id;
          END $$;

        ---------------------------------------------------------------- money
        -- The highest possible cost is written down before anything is sent. A call that never reports back counts in full.
        CREATE FUNCTION app.reserve_call(p_insurer uuid, p_route varchar, p_model varchar, p_most numeric) RETURNS uuid LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE l app.model_limits; v_id uuid := gen_random_uuid(); v_calls bigint; v_day numeric; v_total numeric;
          BEGIN
            PERFORM pg_advisory_xact_lock(80080001); -- one after the other, so two calls cannot both use the last cent
            SELECT * INTO l FROM app.model_limits;
            SELECT count(*) FILTER (WHERE c.at > now() - interval '1 day'), COALESCE(sum(COALESCE(c.cost_usd, c.reserved_usd)) FILTER (WHERE c.at > now() - interval '1 day'), 0),
              COALESCE(sum(COALESCE(c.cost_usd, c.reserved_usd)), 0) INTO v_calls, v_day, v_total FROM app.model_calls c;
            IF p_most < 0 OR v_calls >= l.calls_per_day OR v_day + p_most > l.usd_per_day OR v_total + p_most > l.usd_in_total THEN
              RETURN NULL;
            END IF;
            INSERT INTO app.model_calls (id, at, insurer_id, route, model, outcome, reserved_usd) VALUES (v_id, now(), p_insurer, p_route, p_model, 'Sent', p_most);
            RETURN v_id;
          END $$;
        CREATE FUNCTION app.worker_reserve_call(p_job uuid, p_lease uuid, p_route varchar, p_model varchar, p_most numeric) RETURNS uuid LANGUAGE sql SECURITY DEFINER SET search_path = '' AS
          $$ SELECT app.reserve_call((app.worker_holds_summary(p_job, p_lease)).insurer_id, p_route, p_model, p_most) $$;
        CREATE FUNCTION app.reserve_question(p_model varchar, p_most numeric) RETURNS uuid LANGUAGE sql SECURITY DEFINER SET search_path = '' AS
          $$ SELECT app.reserve_call(app.current_org_id(), 'Light', p_model, p_most) WHERE app.current_staff_role() IN ('InsurerAdmin', 'ProviderAdmin', 'Auditor') $$;
        CREATE FUNCTION app.settle_call(p_call uuid, p_outcome varchar, p_provider varchar, p_input int, p_output int, p_cost numeric, p_ms int) RETURNS void
          LANGUAGE sql SECURITY DEFINER SET search_path = '' AS $$
          UPDATE app.model_calls c SET outcome = p_outcome, provider = p_provider, input_tokens = p_input, output_tokens = p_output, cost_usd = p_cost, milliseconds = p_ms
          WHERE c.id = p_call AND c.outcome = 'Sent' $$;
        CREATE FUNCTION app.model_usage() RETURNS TABLE (calls bigint, usd_today numeric, usd_total numeric, calls_per_day int, usd_per_day numeric, usd_in_total numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT (SELECT count(*) FROM app.model_calls c WHERE c.at > now() - interval '1 day'),
            (SELECT COALESCE(sum(COALESCE(c.cost_usd, c.reserved_usd)), 0) FROM app.model_calls c WHERE c.at > now() - interval '1 day'),
            (SELECT COALESCE(sum(COALESCE(c.cost_usd, c.reserved_usd)), 0) FROM app.model_calls c), l.calls_per_day, l.usd_per_day, l.usd_in_total
          FROM app.model_limits l WHERE app.is_platform_operator() $$;

        REVOKE ALL ON FUNCTION app.worker_take_summary(uuid), app.worker_holds_summary(uuid, uuid), app.worker_summary_facts(uuid, uuid), app.worker_save_checkpoint(uuid, uuid, varchar, jsonb),
          app.worker_save_summary(uuid, uuid, jsonb), app.worker_fail_summary(uuid, uuid), app.reserve_call(uuid, varchar, varchar, numeric), app.worker_reserve_call(uuid, uuid, varchar, varchar, numeric),
          app.reserve_question(varchar, numeric), app.settle_call(uuid, varchar, varchar, int, int, numeric, int), app.model_usage() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.worker_take_summary(uuid), app.worker_summary_facts(uuid, uuid), app.worker_save_checkpoint(uuid, uuid, varchar, jsonb), app.worker_save_summary(uuid, uuid, jsonb),
          app.worker_fail_summary(uuid, uuid), app.worker_reserve_call(uuid, uuid, varchar, varchar, numeric), app.settle_call(uuid, varchar, varchar, int, int, numeric, int) TO zubeclaim_worker;
        GRANT EXECUTE ON FUNCTION app.reserve_question(varchar, numeric), app.settle_call(uuid, varchar, varchar, int, int, numeric, int), app.model_usage() TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
