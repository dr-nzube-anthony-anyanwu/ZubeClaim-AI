using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// The clinic's notes about money that arrived, and what is still unpaid (ADR-043). The notes are written once, and nothing that
/// decides or pays reads them.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20270101000454_ReceivedMoneySecurity")]
public sealed class ReceivedMoneySecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.received_payments ADD CONSTRAINT received_payments_rules CHECK (amount > 0 AND claims BETWEEN 0 AND 100 AND way IN ('BankTransfer', 'Cheque', 'Other')
          AND app.outside_text_ok(reference) AND app.outside_text_ok(taken_back_reason) AND (taken_back_at IS NULL) = (taken_back_by IS NULL) AND (taken_back_at IS NULL) = (taken_back_reason IS NULL));
        ALTER TABLE app.received_parts ADD CONSTRAINT received_parts_rules CHECK (amount > 0);

        ---------------------------------------------------------------- written once, and only taken back
        CREATE FUNCTION app.guard_received_payment() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF (CASE WHEN TG_OP = 'INSERT'
                THEN NEW.provider_id = app.current_org_id() AND NEW.noted_by = app.current_user_id() AND NEW.taken_back_at IS NULL AND NEW.arrived_on BETWEEN app.today() - 730 AND app.today()
                  AND EXISTS (SELECT FROM app.provider_contracts c WHERE c.provider_id = NEW.provider_id AND c.insurer_id = NEW.insurer_id)
                ELSE OLD.taken_back_at IS NULL AND NEW.taken_back_at IS NOT NULL AND NEW.taken_back_by = app.current_user_id()
                  AND to_jsonb(NEW) - ARRAY['taken_back_at', 'taken_back_by', 'taken_back_reason'] = to_jsonb(OLD) - ARRAY['taken_back_at', 'taken_back_by', 'taken_back_reason'] END) IS NOT TRUE THEN
              RAISE EXCEPTION 'This note cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_received_payment BEFORE INSERT OR UPDATE ON app.received_payments FOR EACH ROW EXECUTE FUNCTION app.guard_received_payment();
        CREATE FUNCTION app.guard_received_part() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE p app.received_payments;
          BEGIN
            SELECT * INTO p FROM app.received_payments x WHERE x.id = NEW.payment_id FOR UPDATE;
            -- The number of claims was fixed with the note, and together they are never more than what arrived.
            IF (p.provider_id = app.current_org_id() AND p.noted_by = app.current_user_id() AND p.taken_back_at IS NULL
                AND (SELECT count(*) < p.claims AND COALESCE(sum(o.amount), 0) + NEW.amount <= p.amount FROM app.received_parts o WHERE o.payment_id = p.id)
                AND EXISTS (SELECT FROM app.claims c WHERE c.id = NEW.claim_id AND c.provider_id = p.provider_id AND c.insurer_id = p.insurer_id AND c.state <> 'Draft')) IS NOT TRUE THEN
              RAISE EXCEPTION 'This note cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_received_part BEFORE INSERT ON app.received_parts FOR EACH ROW EXECUTE FUNCTION app.guard_received_part();

        ---------------------------------------------------------------- what the clinic's billing may ask
        CREATE FUNCTION app.is_clinic_billing() RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT COALESCE(app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk'), false) AND app.clinic_may(4) $$;
        -- Every claim that was sent, with what was billed, agreed and noted as arrived. A decision that waits for its second reviewer looks like "being reviewed".
        -- An offered part counts as agreed once the clinic accepted it or the 14 days for an appeal are over, as in is_payable.
        CREATE FUNCTION app.clinic_money() RETURNS TABLE (claim_id uuid, insurer_id uuid, insurer varchar, member_number varchar, service_date date, state text, part text, sent_on date,
            billed numeric, agreed numeric, open numeric, paid_on date, arrived numeric, last_arrived_on date) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT f.id, f.insurer_id, o.display_name, m.member_number, f.service_date, CASE f.state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' ELSE f.state END, p.part, f.sent_on, f.billed, f.agreed,
            CASE p.part WHEN 'Agreed' THEN f.agreed - f.arrived WHEN 'YourTurn' THEN CASE WHEN f.state = 'PartiallyApproved' THEN f.offered ELSE f.billed END WHEN 'WithInsurer' THEN f.billed ELSE 0 END,
            f.paid_on, f.arrived, f.last_arrived_on
          FROM (SELECT c.id, c.insurer_id, c.member_id, c.service_date, c.state::text AS state, (r.sent_at AT TIME ZONE 'Africa/Lagos')::date AS sent_on, r.billed, COALESCE(d.insurer_pays, 0) AS offered,
              CASE WHEN c.state IN ('Approved', 'SettlementPending', 'SettlementFailed', 'Settled') OR (c.state = 'PartiallyApproved' AND (c.accepted_at IS NOT NULL OR d.effective_at <= now() - interval '14 days'))
                THEN COALESCE(d.insurer_pays, 0) ELSE 0 END AS agreed,
              CASE WHEN c.state = 'Settled' THEN (SELECT max((s.completed_at AT TIME ZONE 'Africa/Lagos')::date) FROM app.settlements s WHERE s.claim_id = c.id AND s.kind = 'Payment' AND s.state = 'Paid') END AS paid_on,
              a.arrived, a.last_arrived_on
            FROM app.claims c
            CROSS JOIN LATERAL (SELECT min(v.submitted_at) AS sent_at, (array_agg(v.total ORDER BY v.number DESC))[1] AS billed FROM app.claim_revisions v WHERE v.claim_id = c.id AND v.submitted_at IS NOT NULL) r
            LEFT JOIN LATERAL app.effective_decision(c.id) d ON true
            CROSS JOIN LATERAL (SELECT COALESCE(sum(x.amount), 0) AS arrived, max(n.arrived_on) AS last_arrived_on FROM app.received_parts x JOIN app.received_payments n ON n.id = x.payment_id
              WHERE x.claim_id = c.id AND n.taken_back_at IS NULL) a
            WHERE c.provider_id = app.current_org_id() AND app.is_clinic_billing() AND r.sent_at IS NOT NULL) f
          CROSS JOIN LATERAL (SELECT CASE WHEN f.state IN ('Submitted', 'UnderReview', 'AwaitingSecondApproval', 'Resubmitted', 'AppealPending') THEN 'WithInsurer' WHEN f.agreed > f.arrived THEN 'Agreed'
            WHEN f.state = 'NeedsInformation' OR (f.state = 'PartiallyApproved' AND f.agreed = 0) THEN 'YourTurn' END AS part) p
          JOIN app.organizations o ON o.id = f.insurer_id JOIN app.insured_members m ON m.id = f.member_id $$;
        -- Why insurers accepted less than the bill, in the last year. Only the newest decision of a claim counts, and no patient and no note is named.
        CREATE FUNCTION app.refusal_reasons() RETURNS TABLE (insurer varchar, reason varchar, claims int, not_paid numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT o.display_name, d.reason, count(*)::int, sum(d.submitted - d.allowed) FROM app.claims c CROSS JOIN LATERAL app.effective_decision(c.id) e JOIN app.claim_decisions d ON d.id = e.id
          JOIN app.organizations o ON o.id = c.insurer_id
          WHERE c.provider_id = app.current_org_id() AND app.is_clinic_billing() AND d.allowed < d.submitted AND e.effective_at > now() - interval '1 year' GROUP BY o.id, o.display_name, d.reason
          ORDER BY o.display_name, count(*) DESC, d.reason $$;
        -- From sending a claim to the first answer, in the last year, without the time in which the clinic had to answer a question.
        CREATE FUNCTION app.insurer_answer_times() RETURNS TABLE (insurer varchar, answers int, median_hours double precision, longest_hours double precision, waiting int) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          WITH steps AS (SELECT c.id, c.insurer_id, c.state, e."to", e.at, e.claim_version, lead(e.at) OVER (PARTITION BY c.id ORDER BY e.claim_version) AS until,
                bool_or(e."to" IN ('Approved', 'PartiallyApproved', 'Denied')) OVER (PARTITION BY c.id ORDER BY e.claim_version) AS is_answered
              FROM app.claims c JOIN app.claim_events e ON e.claim_id = c.id WHERE c.provider_id = app.current_org_id() AND app.is_clinic_billing()),
            each AS (SELECT s.id, s.insurer_id, s.state, min(s.at) FILTER (WHERE s.is_answered) AS answered_at,
                sum(extract(epoch FROM greatest(s.until - s.at, interval '0')) / 3600) FILTER (WHERE NOT s.is_answered AND s."to" IN ('Submitted', 'UnderReview', 'AwaitingSecondApproval', 'Resubmitted'))::double precision AS hours
              FROM steps s GROUP BY s.id, s.insurer_id, s.state)
          SELECT o.display_name, (count(*) FILTER (WHERE x.is_new))::int, percentile_cont(0.5) WITHIN GROUP (ORDER BY x.hours) FILTER (WHERE x.is_new), max(x.hours) FILTER (WHERE x.is_new),
            (count(*) FILTER (WHERE x.state IN ('Submitted', 'UnderReview', 'AwaitingSecondApproval', 'Resubmitted', 'AppealPending')))::int
          FROM (SELECT y.*, COALESCE(y.answered_at > now() - interval '1 year', false) AS is_new FROM each y) x JOIN app.organizations o ON o.id = x.insurer_id GROUP BY o.id, o.display_name
          HAVING count(*) FILTER (WHERE x.is_new OR x.state IN ('Submitted', 'UnderReview', 'AwaitingSecondApproval', 'Resubmitted', 'AppealPending')) > 0 ORDER BY o.display_name $$;
        CREATE FUNCTION app.received_notes(p_most int) RETURNS TABLE (id uuid, insurer varchar, amount numeric, arrived_on date, way varchar, reference varchar, noted_by varchar, noted_at timestamptz,
            taken_back_by varchar, taken_back_at timestamptz, taken_back_reason varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT n.id, o.display_name, n.amount, n.arrived_on, n.way, n.reference, COALESCE(a.display_name, 'Someone who left'), n.noted_at, CASE WHEN n.taken_back_at IS NOT NULL THEN COALESCE(b.display_name, 'Someone who left') END,
            n.taken_back_at, n.taken_back_reason
          FROM app.received_payments n JOIN app.organizations o ON o.id = n.insurer_id LEFT JOIN identity.users a ON a.id = n.noted_by LEFT JOIN identity.users b ON b.id = n.taken_back_by
          WHERE n.provider_id = app.current_org_id() AND app.is_clinic_billing() ORDER BY n.arrived_on DESC, n.noted_at DESC LIMIT least(p_most, 500) $$;

        ---------------------------------------------------------------- who may do what. The insurer, the patient and the other desks have no way in.
        ALTER TABLE app.received_payments ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.received_parts ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.received_payments, app.received_parts TO zubeclaim_app;
        GRANT UPDATE (taken_back_by, taken_back_at, taken_back_reason) ON app.received_payments TO zubeclaim_app;
        CREATE POLICY read_received_payments ON app.received_payments FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY note_received_payments ON app.received_payments FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY take_back_received_payments ON app.received_payments FOR UPDATE TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY read_received_parts ON app.received_parts FOR SELECT TO zubeclaim_app USING (payment_id IN (SELECT p.id FROM app.received_payments p));
        CREATE POLICY add_received_parts ON app.received_parts FOR INSERT TO zubeclaim_app WITH CHECK (payment_id IN (SELECT p.id FROM app.received_payments p));
        REVOKE ALL ON FUNCTION app.guard_received_payment(), app.guard_received_part(), app.is_clinic_billing(), app.clinic_money(), app.refusal_reasons(), app.insurer_answer_times(), app.received_notes(int) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.is_clinic_billing(), app.clinic_money(), app.refusal_reasons(), app.insurer_answer_times(), app.received_notes(int) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
