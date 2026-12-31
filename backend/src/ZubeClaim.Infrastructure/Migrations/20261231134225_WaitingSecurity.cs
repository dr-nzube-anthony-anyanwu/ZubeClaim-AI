using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// The insurer's time to answer, treatment without an answer, files on a request, and withdrawing an approval (ADR-042). Silence never approves.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261231134225_WaitingSecurity")]
public sealed class WaitingSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.insurer_settings ADD CONSTRAINT insurer_settings_answer_time CHECK (answer_hours BETWEEN 1 AND 24 AND late_days BETWEEN 2 AND 30);
        ALTER TABLE app.authorizations ADD CONSTRAINT authorizations_answer_hours CHECK (answer_hours BETWEEN 1 AND 24);
        ALTER TABLE app.authorizations DROP CONSTRAINT authorizations_term;
        ALTER TABLE app.authorizations ADD CONSTRAINT authorizations_term CHECK ( CASE WHEN (code IS NULL) THEN ((valid_from IS NULL) AND (valid_until IS NULL) AND (held_until IS NULL) AND ((state)::text <> ALL ((ARRAY['Approved'::character varying, 'PartiallyApproved'::character varying])::text[]))) ELSE ((valid_from <= valid_until) AND (valid_until < held_until) AND ((state)::text = ANY ((ARRAY['Approved'::character varying, 'PartiallyApproved'::character varying, 'Cancelled'::character varying, 'Withdrawn'::character varying])::text[]))) END);
        ALTER TABLE app.treatment_notes ADD CONSTRAINT treatment_notes_rules CHECK (reason IN ('Urgent', 'NoAnswer') AND (revoked_at IS NULL) = (revoked_by IS NULL));
        ALTER TABLE app.authorization_files ADD CONSTRAINT authorization_files_rules CHECK (scan IN ('Waiting', 'Clean', 'Infected') AND size BETWEEN 1 AND 10485760 AND octet_length(sha256) = 32
          AND content_type IN ('application/pdf', 'image/png', 'image/jpeg'));
        ALTER TABLE app.authorization_withdrawals ADD CONSTRAINT authorization_withdrawals_rules CHECK (length(reason) BETWEEN 5 AND 1000 AND (agreed IS NULL) = (answered_by IS NULL) AND (agreed IS NULL) = (answered_at IS NULL)
          AND answered_by IS DISTINCT FROM asked_by AND (needs_second_person OR agreed IS NULL));
        -- One more setting whose old and new value may stand in the activity record.
        ALTER TABLE app.audit_events DROP CONSTRAINT audit_detail_settings_only;
        ALTER TABLE app.audit_events ADD CONSTRAINT audit_detail_settings_only CHECK (((detail IS NULL) OR ((action)::text = ANY ((ARRAY['settings.second_approval_changed'::character varying, 'settings.authorization_days_changed'::character varying, 'settings.answer_time_changed'::character varying, 'organization.status_changed'::character varying])::text[])) OR (((action)::text = 'organization.created'::text) AND ((detail)::text = ANY ((ARRAY['CalledPublicNumber'::character varying, 'MetInPerson'::character varying, 'OfficialRegister'::character varying, 'KnownPartner'::character varying])::text[]))) OR (((action)::text = 'organization.request_refused'::text) AND ((detail)::text = ANY ((ARRAY['CouldNotVerify'::character varying, 'NotAnEyeCareOrInsuranceOrganization'::character varying, 'AlreadyHasAccess'::character varying, 'Incomplete'::character varying])::text[])))));

        ---------------------------------------------------------------- the insurer's own promise
        CREATE FUNCTION app.answer_hours(p_insurer uuid) RETURNS int LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$ SELECT COALESCE((SELECT s.answer_hours FROM app.insurer_settings s WHERE s.insurer_id = p_insurer), 1) $$;
        CREATE FUNCTION app.late_days(p_insurer uuid) RETURNS int LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$ SELECT COALESCE((SELECT s.late_days FROM app.insurer_settings s WHERE s.insurer_id = p_insurer), 14) $$;
        -- The clock runs while the insurer has to act, and rests while the clinic has to. It is worked out from the history on every page, so no job can
        -- miss it. Asking a second reviewer changes nothing here. Time never runs backwards, also if a computer's clock does.
        CREATE FUNCTION app.answer_clock(p_authorization uuid) RETURNS TABLE (hours int, due_at timestamptz, remaining interval, is_over boolean, pauses int, is_answered boolean)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          WITH steps AS (SELECT e."to", e.at, lead(e.at) OVER (ORDER BY e.authorization_version) AS until FROM app.authorization_events e WHERE e.authorization_id = p_authorization),
            spent AS (SELECT COALESCE(sum(greatest(s.until - s.at, interval '0')) FILTER (WHERE s.until IS NOT NULL AND s."to" IN ('Requested', 'UnderReview', 'AwaitingSecondApproval')), interval '0') AS before,
              max(s.at) FILTER (WHERE s.until IS NULL) AS last_at, (count(*) FILTER (WHERE s."to" = 'NeedsInformation'))::int AS pauses, bool_or(s."to" IN ('Approved', 'PartiallyApproved', 'Refused')) AS answered FROM steps s)
          SELECT a.answer_hours, CASE WHEN w.running THEN s.last_at + make_interval(hours => a.answer_hours) - s.before END,
            CASE WHEN a.state = 'NeedsInformation' THEN greatest(make_interval(hours => a.answer_hours) - s.before, interval '0') END,
            a.state <> 'Cancelled' AND s.before + CASE WHEN w.running THEN greatest(now() - s.last_at, interval '0') ELSE interval '0' END >= make_interval(hours => a.answer_hours), s.pauses, s.answered
          FROM app.authorizations a CROSS JOIN spent s CROSS JOIN LATERAL (SELECT a.state IN ('Requested', 'UnderReview', 'AwaitingSecondApproval') AS running) w WHERE a.id = p_authorization AND a.answer_hours IS NOT NULL $$;
        -- For the two sides of a request.
        CREATE FUNCTION app.answer_clocks(p_ids uuid[]) RETURNS TABLE (id uuid, hours int, due_at timestamptz, remaining_minutes int, is_over boolean, pauses int, is_answered boolean) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT a.id, c.hours, c.due_at, ceil(extract(epoch FROM c.remaining) / 60)::int, c.is_over, c.pauses, c.is_answered
          FROM app.authorizations a CROSS JOIN LATERAL app.answer_clock(a.id) c WHERE a.id = ANY (p_ids) AND ((a.provider_id = app.current_org_id() AND app.clinic_may(2)) OR a.insurer_id = app.current_org_id()) $$;
        CREATE FUNCTION app.is_treated(p_authorization uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT EXISTS (SELECT FROM app.treatment_notes n WHERE n.authorization_id = p_authorization AND n.revoked_at IS NULL) $$;
        -- In percent, of what was answered in the last 30 days. For the insurer itself.
        CREATE FUNCTION app.answered_in_time(p_insurer uuid) RETURNS int LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT (100 * count(*) FILTER (WHERE NOT c.is_over) / NULLIF(count(*), 0))::int FROM app.authorizations a CROSS JOIN LATERAL app.answer_clock(a.id) c
          WHERE a.insurer_id = p_insurer AND a.insurer_id = app.current_org_id() AND a.created_at > now() - interval '30 days' AND c.is_answered $$;

        ---------------------------------------------------------------- treated before an answer
        CREATE FUNCTION app.guard_treatment_note() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE a app.authorizations;
          BEGIN
            SELECT * INTO a FROM app.authorizations x WHERE x.id = NEW.authorization_id FOR UPDATE;
            IF TG_OP = 'UPDATE' THEN
              IF (a.provider_id = app.current_org_id() AND OLD.revoked_at IS NULL AND NEW.revoked_at IS NOT NULL AND NEW.revoked_by = app.current_user_id()) IS NOT TRUE THEN
                RAISE EXCEPTION 'A note can only be marked as a mistake, once' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            IF (a.provider_id = app.current_org_id() AND NEW.noted_by = app.current_user_id() AND NEW.revoked_at IS NULL AND a.late_reason IS NULL
                AND a.state IN ('Requested', 'UnderReview', 'NeedsInformation', 'AwaitingSecondApproval') AND NEW.treated_on BETWEEN (a.created_at AT TIME ZONE 'Africa/Lagos')::date AND app.today()
                AND (NEW.reason = 'Urgent' OR (SELECT c.is_over FROM app.answer_clock(a.id) c))) IS NOT TRUE THEN
              RAISE EXCEPTION 'Treatment cannot be noted now' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_treatment_note BEFORE INSERT OR UPDATE ON app.treatment_notes FOR EACH ROW EXECUTE FUNCTION app.guard_treatment_note();

        ---------------------------------------------------------------- files on a request
        CREATE FUNCTION app.guard_authorization_file() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE a app.authorizations;
          BEGIN
            IF TG_OP = 'UPDATE' THEN
              IF OLD.scan <> 'Waiting' OR NEW.scan NOT IN ('Clean', 'Infected') THEN
                RAISE EXCEPTION 'A scan result is final' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            SELECT * INTO a FROM app.authorizations x WHERE x.id = COALESCE(NEW.authorization_id, OLD.authorization_id) FOR UPDATE;
            IF (a.provider_id = app.current_org_id() AND a.state IN ('Requested', 'UnderReview', 'NeedsInformation', 'AwaitingSecondApproval') AND CASE WHEN TG_OP = 'DELETE' THEN OLD.scan <> 'Clean'
                ELSE NEW.scan = 'Waiting' AND NEW.uploaded_by = app.current_user_id() AND (SELECT count(*) FROM app.authorization_files f WHERE f.authorization_id = a.id) < 5 END) IS NOT TRUE THEN
              RAISE EXCEPTION 'This file cannot be added or taken away' USING ERRCODE = 'ZC003';
            END IF;
            RETURN COALESCE(NEW, OLD);
          END $$;
        CREATE TRIGGER guard_authorization_file BEFORE INSERT OR UPDATE OR DELETE ON app.authorization_files FOR EACH ROW EXECUTE FUNCTION app.guard_authorization_file();

        ---------------------------------------------------------------- withdrawing an approval
        -- Any reviewer of the insurer, also the one who approved, but never about themselves or their child.
        CREATE FUNCTION app.may_withdraw(p_authorization uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT app.current_staff_role() = 'ClaimsReviewer' AND EXISTS (SELECT FROM app.authorizations a WHERE a.id = p_authorization AND a.insurer_id = app.current_org_id() AND NOT app.concerns_me(a.member_id)) $$;
        CREATE FUNCTION app.can_withdraw(p_authorization uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT EXISTS (SELECT FROM app.authorizations a WHERE a.id = p_authorization AND a.state IN ('Approved', 'PartiallyApproved') AND app.today() < a.treatment_date AND NOT app.is_treated(a.id)
            AND NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = a.id AND k.ended_at IS NULL)) $$;
        CREATE FUNCTION app.guard_withdrawal() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            PERFORM FROM app.authorizations x WHERE x.id = NEW.authorization_id FOR UPDATE;
            IF TG_OP = 'INSERT' THEN
              IF (app.may_withdraw(NEW.authorization_id) AND app.can_withdraw(NEW.authorization_id) AND NEW.asked_by = app.current_user_id() AND NEW.agreed IS NULL AND NEW.needs_second_person =
                  (SELECT d.needs_second_approval FROM app.authorization_decisions d WHERE d.authorization_id = NEW.authorization_id ORDER BY d.round DESC LIMIT 1)) IS NOT TRUE THEN
                RAISE EXCEPTION 'This approval cannot be withdrawn' USING ERRCODE = 'ZC003';
              END IF;
            ELSIF (OLD.agreed IS NULL AND NEW.agreed IS NOT NULL AND NEW.answered_by = app.current_user_id() AND app.may_withdraw(NEW.authorization_id) AND (NOT NEW.agreed OR app.can_withdraw(NEW.authorization_id))) IS NOT TRUE THEN
              RAISE EXCEPTION 'Another reviewer must agree' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_withdrawal BEFORE INSERT OR UPDATE ON app.authorization_withdrawals FOR EACH ROW EXECUTE FUNCTION app.guard_withdrawal();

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
              -- A file came or went. Nothing else changes, and it works the same while a second reviewer is asked.
              IF side = 'Provider' THEN
                ready := NEW.state IN ('Requested', 'UnderReview', 'NeedsInformation', 'AwaitingSecondApproval') AND NEW.assigned_to IS NOT DISTINCT FROM OLD.assigned_to;
              END IF;
            ELSIF (OLD.state, NEW.state, side) NOT IN (('Requested', 'UnderReview', 'Reviewer'), ('UnderReview', 'NeedsInformation', 'Reviewer'), ('NeedsInformation', 'Requested', 'Provider'),
                ('UnderReview', 'Approved', 'Reviewer'), ('UnderReview', 'PartiallyApproved', 'Reviewer'), ('UnderReview', 'Refused', 'Reviewer'), ('UnderReview', 'AwaitingSecondApproval', 'Reviewer'),
                ('AwaitingSecondApproval', 'Approved', 'Reviewer'), ('AwaitingSecondApproval', 'PartiallyApproved', 'Reviewer'), ('AwaitingSecondApproval', 'UnderReview', 'Reviewer'),
                ('Requested', 'Cancelled', 'Provider'), ('UnderReview', 'Cancelled', 'Provider'), ('NeedsInformation', 'Cancelled', 'Provider'), ('AwaitingSecondApproval', 'Cancelled', 'Provider'),
                ('Approved', 'Cancelled', 'Provider'), ('PartiallyApproved', 'Cancelled', 'Provider'), ('Approved', 'Withdrawn', 'Reviewer'), ('PartiallyApproved', 'Withdrawn', 'Reviewer')) THEN
              ready := false;
            ELSIF OLD.state = 'Requested' AND NEW.state = 'UnderReview' THEN
              ready := NEW.assigned_to = me AND app.may_decide_authorization(NEW.id);
            ELSIF NEW.state = 'Cancelled' THEN
              ready := NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = NEW.id AND k.ended_at IS NULL);
            ELSIF NEW.state = 'Withdrawn' THEN
              -- can_withdraw still sees the old row here.
              ready := app.may_withdraw(NEW.id) AND app.can_withdraw(NEW.id) AND EXISTS (SELECT FROM app.authorization_withdrawals w WHERE w.authorization_id = NEW.id
                AND CASE WHEN w.needs_second_person THEN w.agreed AND w.answered_by = me ELSE w.asked_by = me END);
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
        CREATE OR REPLACE FUNCTION app.end_hold()
         RETURNS trigger
         LANGUAGE plpgsql
         SECURITY DEFINER
         SET search_path TO ''
        AS $$
          BEGIN
            IF TG_TABLE_NAME = 'authorization_confirmations' THEN
              UPDATE app.authorization_holds h SET released_at = now() WHERE h.released_at IS NULL
                AND h.authorization_id = (SELECT d.authorization_id FROM app.authorization_decisions d WHERE d.id = (to_jsonb(NEW) ->> 'decision_id')::uuid);
            ELSIF to_jsonb(NEW) ->> 'state' IN ('Cancelled', 'Withdrawn') THEN
              UPDATE app.authorization_holds h SET released_at = now() WHERE h.released_at IS NULL AND h.authorization_id = NEW.id;
            ELSE
              UPDATE app.authorization_holds h SET held_until = (to_jsonb(NEW) ->> 'held_until')::date WHERE h.released_at IS NULL AND h.authorization_id = NEW.id;
            END IF;
            RETURN NULL;
          END $$;
        DROP TRIGGER end_hold ON app.authorizations;
        CREATE TRIGGER end_hold AFTER UPDATE OF state ON app.authorizations FOR EACH ROW WHEN (NEW.state <> OLD.state AND NEW.state IN ('Cancelled', 'Withdrawn', 'Approved', 'PartiallyApproved')) EXECUTE FUNCTION app.end_hold();
        CREATE OR REPLACE FUNCTION app.guard_visit()
         RETURNS trigger
         LANGUAGE plpgsql
         SECURITY DEFINER
         SET search_path TO ''
        AS $$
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
                OR EXISTS (SELECT FROM app.authorizations a WHERE a.visit_id = NEW.id AND a.state NOT IN ('Refused', 'Cancelled', 'Withdrawn')
                  AND NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = a.id AND k.ended_at IS NULL)))) THEN
              RAISE EXCEPTION 'This visit cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;

        ---------------------------------------------------------------- the same pages, with the time
        DROP FUNCTION app.visit_requests(uuid);
        CREATE FUNCTION app.visit_requests(p_visit uuid)
         RETURNS TABLE(id uuid, state text, valid_until date, services text[], is_open boolean, is_over boolean, is_treated boolean)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT a.id, CASE a.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE a.state END, a.valid_until, (SELECT array_agg(l.description::text ORDER BY l.position) FROM app.authorization_lines l WHERE l.authorization_id = a.id),
            a.state NOT IN ('Refused', 'Cancelled', 'Withdrawn') AND NOT EXISTS (SELECT FROM app.claim_authorizations k WHERE k.authorization_id = a.id AND k.ended_at IS NULL),
            COALESCE((SELECT c.is_over AND NOT c.is_answered FROM app.answer_clock(a.id) c), false), app.is_treated(a.id)
          FROM app.authorizations a WHERE a.visit_id = p_visit AND a.provider_id = app.current_org_id() AND app.clinic_may(3) ORDER BY a.created_at $$;
        DROP FUNCTION app.my_authorizations();
        CREATE FUNCTION app.my_authorizations()
         RETURNS TABLE(id uuid, clinic character varying, insurer character varying, treatment_date date, state text, code character varying, valid_until date, note character varying, is_used boolean, is_over boolean, requested_at timestamp with time zone)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
          SELECT a.id, p.display_name, i.display_name, a.treatment_date, CASE a.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE a.state END, a.code, a.valid_until,
            CASE WHEN a.state IN ('Approved', 'PartiallyApproved', 'Refused') THEN (SELECT d.note FROM app.authorization_decisions d WHERE d.authorization_id = a.id ORDER BY d.round DESC LIMIT 1)
              WHEN a.state = 'Withdrawn' THEN (SELECT e.note FROM app.authorization_events e WHERE e.authorization_id = a.id AND e."to" = 'Withdrawn') END,
            EXISTS (SELECT FROM app.claim_authorizations k JOIN app.claims c ON c.id = k.claim_id WHERE k.authorization_id = a.id AND k.ended_at IS NULL AND c.state NOT IN ('Draft', 'Cancelled')),
            -- Only that the time is over, without details.
            COALESCE((SELECT k.is_over AND NOT k.is_answered FROM app.answer_clock(a.id) k), false), a.created_at
          FROM app.authorizations a JOIN app.organizations p ON p.id = a.provider_id JOIN app.organizations i ON i.id = a.insurer_id
          WHERE a.member_id IN (SELECT x.id FROM app.viewed_members() x) ORDER BY a.created_at DESC LIMIT 200 $$;
        DROP FUNCTION app.work_list();
        CREATE FUNCTION app.work_list()
         RETURNS TABLE(kind text, id uuid, person text, partner character varying, care_on date, state text, is_used boolean, is_accepted boolean, until date, is_mine_to_check boolean, is_over boolean, is_treated boolean, taken_by uuid, taken_by_name character varying, at timestamp with time zone)
         LANGUAGE sql
         STABLE SECURITY DEFINER
         SET search_path TO ''
        AS $$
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
          SELECT w.kind, w.id, w.person, w.partner, w.care_on, w.state, w.is_used, w.is_accepted, w.until, w.to_check,
            w.kind = 'Authorization' AND COALESCE((SELECT c.is_over AND NOT c.is_answered FROM app.answer_clock(w.id) c), false), w.kind = 'Authorization' AND app.is_treated(w.id), t.taken_by, u.display_name, w.at
          FROM work w LEFT JOIN app.work_tasks t ON t.provider_id = app.current_org_id() AND t.kind = w.kind AND t.subject_id = w.id LEFT JOIN identity.users u ON u.id = t.taken_by
          WHERE app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') AND app.clinic_may(7) $$;

        ---------------------------------------------------------------- who may do what
        DROP POLICY request_authorizations ON app.authorizations;
        CREATE POLICY request_authorizations ON app.authorizations FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id()) AND created_by = (SELECT app.current_user_id()) AND state = 'Requested' AND version = 1
          AND assigned_to IS NULL AND code IS NULL AND answer_hours = app.answer_hours(insurer_id) AND treatment_date >= (SELECT app.today()) - 1 - app.late_days(insurer_id) AND (late_reason IS NOT NULL OR treatment_date >= (SELECT app.today()) - 1)
          AND EXISTS (SELECT FROM app.claimable_check(eligibility_check_id) k WHERE k.insurer_id = authorizations.insurer_id AND k.member_id = authorizations.member_id AND k.enrollment_id = authorizations.enrollment_id
            AND k.service_date = authorizations.treatment_date));
        GRANT UPDATE (answer_hours, late_days) ON app.insurer_settings TO zubeclaim_app;
        ALTER TABLE app.treatment_notes ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_files ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.authorization_withdrawals ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.treatment_notes, app.authorization_files, app.authorization_withdrawals TO zubeclaim_app;
        GRANT UPDATE (revoked_by, revoked_at) ON app.treatment_notes TO zubeclaim_app;
        GRANT UPDATE (scan, scanned_at) ON app.authorization_files TO zubeclaim_app;
        GRANT DELETE ON app.authorization_files TO zubeclaim_app;
        GRANT UPDATE (agreed, answered_by, answered_at) ON app.authorization_withdrawals TO zubeclaim_app;
        -- Whoever sees the request sees the clinic's note.
        CREATE POLICY read_treatment_notes ON app.treatment_notes FOR SELECT TO zubeclaim_app USING (authorization_id IN (SELECT a.id FROM app.authorizations a));
        CREATE POLICY add_treatment_notes ON app.treatment_notes FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND a.provider_id = (SELECT app.current_org_id())));
        CREATE POLICY revoke_treatment_notes ON app.treatment_notes FOR UPDATE TO zubeclaim_app USING (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND a.provider_id = (SELECT app.current_org_id())));
        -- Files: the clinic's insurance desk, and the reviewers of that insurer. Not its administrator, not its auditor.
        CREATE POLICY read_authorization_files ON app.authorization_files FOR SELECT TO zubeclaim_app USING (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id
          AND (a.provider_id = (SELECT app.current_org_id()) OR (SELECT app.current_staff_role()) = 'ClaimsReviewer')));
        CREATE POLICY add_authorization_files ON app.authorization_files FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND a.provider_id = (SELECT app.current_org_id())));
        CREATE POLICY scan_authorization_files ON app.authorization_files FOR UPDATE TO zubeclaim_app USING (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND a.provider_id = (SELECT app.current_org_id())));
        CREATE POLICY remove_authorization_files ON app.authorization_files FOR DELETE TO zubeclaim_app USING (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND a.provider_id = (SELECT app.current_org_id())));
        -- Asking a colleague to withdraw stays inside the insurer.
        CREATE POLICY read_withdrawals ON app.authorization_withdrawals FOR SELECT TO zubeclaim_app USING (EXISTS (SELECT FROM app.authorizations a WHERE a.id = authorization_id AND a.insurer_id = (SELECT app.current_org_id())));
        CREATE POLICY ask_withdrawals ON app.authorization_withdrawals FOR INSERT TO zubeclaim_app WITH CHECK (app.may_withdraw(authorization_id));
        CREATE POLICY answer_withdrawals ON app.authorization_withdrawals FOR UPDATE TO zubeclaim_app USING (app.may_withdraw(authorization_id));
        CREATE POLICY insurance_desk_only ON app.treatment_notes AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        CREATE POLICY insurance_desk_only ON app.authorization_files AS RESTRICTIVE FOR ALL TO zubeclaim_app USING ((SELECT app.clinic_may(2))) WITH CHECK ((SELECT app.clinic_may(2)));
        REVOKE ALL ON FUNCTION app.answer_hours(uuid), app.late_days(uuid), app.answer_clock(uuid), app.answer_clocks(uuid[]), app.is_treated(uuid), app.answered_in_time(uuid), app.guard_treatment_note(), app.guard_authorization_file(),
          app.may_withdraw(uuid), app.can_withdraw(uuid), app.guard_withdrawal(), app.visit_requests(uuid), app.my_authorizations(), app.work_list() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.answer_hours(uuid), app.late_days(uuid), app.answer_clocks(uuid[]), app.answered_in_time(uuid), app.may_withdraw(uuid), app.visit_requests(uuid), app.my_authorizations(), app.work_list() TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
