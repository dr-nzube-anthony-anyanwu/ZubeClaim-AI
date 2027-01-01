using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// The clinic's notes about bills to insurers outside ZubeClaim, and about the money that arrived for them (ADR-043). They are written
/// once, and like every outside record they have no way to a claim, a decision or a payment here (ADR-039).
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20270101051047_OutsideMoneySecurity")]
public sealed class OutsideMoneySecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        -- Both new fields may be empty. Records from before have neither.
        ALTER TABLE app.outside_records ADD CONSTRAINT outside_records_asked CHECK ((asked_at IS NULL OR asked_at <= answered_at)
          AND (refusal IS NULL OR (answer <> 'Yes' AND refusal IN ('NotCovered', 'PriceTooHigh', 'LimitReached', 'NotInsured', 'PapersMissing', 'NoReasonGiven', 'Other'))));
        ALTER TABLE app.outside_bills ADD CONSTRAINT outside_bills_rules CHECK (amount > 0
          AND app.outside_text_ok(taken_back_reason) AND (taken_back_at IS NULL) = (taken_back_by IS NULL) AND (taken_back_at IS NULL) = (taken_back_reason IS NULL));
        ALTER TABLE app.outside_payments ADD CONSTRAINT outside_payments_rules CHECK (amount > 0 AND bills BETWEEN 0 AND 100 AND way IN ('BankTransfer', 'Cheque', 'Other')
          AND app.outside_text_ok(reference) AND app.outside_text_ok(taken_back_reason) AND (taken_back_at IS NULL) = (taken_back_by IS NULL) AND (taken_back_at IS NULL) = (taken_back_reason IS NULL));
        ALTER TABLE app.outside_payment_parts ADD CONSTRAINT outside_payment_parts_rules CHECK (amount > 0);

        ---------------------------------------------------------------- written once, and only taken back
        CREATE FUNCTION app.guard_outside_bill() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE r app.outside_records;
          BEGIN
            IF TG_OP = 'INSERT' THEN
              SELECT * INTO r FROM app.outside_records x WHERE x.id = NEW.record_id FOR SHARE;
            END IF;
            IF (CASE WHEN TG_OP = 'INSERT'
                THEN NEW.provider_id = app.current_org_id() AND NEW.noted_by = app.current_user_id() AND NEW.taken_back_at IS NULL
                  AND r.provider_id = NEW.provider_id AND r.answer <> 'No' AND r.state <> 'Ended' AND NEW.sent_on BETWEEN r.service_date AND app.today()
                ELSE OLD.taken_back_at IS NULL AND NEW.taken_back_at IS NOT NULL AND NEW.taken_back_by = app.current_user_id()
                  AND to_jsonb(NEW) - ARRAY['taken_back_at', 'taken_back_by', 'taken_back_reason'] = to_jsonb(OLD) - ARRAY['taken_back_at', 'taken_back_by', 'taken_back_reason']
                  AND NOT EXISTS (SELECT FROM app.outside_payment_parts x JOIN app.outside_payments p ON p.id = x.payment_id WHERE x.bill_id = NEW.id AND p.taken_back_at IS NULL) END) IS NOT TRUE THEN
              RAISE EXCEPTION 'This note cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_outside_bill BEFORE INSERT OR UPDATE ON app.outside_bills FOR EACH ROW EXECUTE FUNCTION app.guard_outside_bill();
        CREATE FUNCTION app.guard_outside_payment() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF (CASE WHEN TG_OP = 'INSERT'
                THEN NEW.provider_id = app.current_org_id() AND NEW.noted_by = app.current_user_id() AND NEW.taken_back_at IS NULL AND NEW.arrived_on BETWEEN app.today() - 730 AND app.today()
                  AND EXISTS (SELECT FROM app.outside_insurers i WHERE i.id = NEW.insurer_id AND i.provider_id = NEW.provider_id)
                ELSE OLD.taken_back_at IS NULL AND NEW.taken_back_at IS NOT NULL AND NEW.taken_back_by = app.current_user_id()
                  AND to_jsonb(NEW) - ARRAY['taken_back_at', 'taken_back_by', 'taken_back_reason'] = to_jsonb(OLD) - ARRAY['taken_back_at', 'taken_back_by', 'taken_back_reason'] END) IS NOT TRUE THEN
              RAISE EXCEPTION 'This note cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_outside_payment BEFORE INSERT OR UPDATE ON app.outside_payments FOR EACH ROW EXECUTE FUNCTION app.guard_outside_payment();
        CREATE FUNCTION app.guard_outside_payment_part() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE p app.outside_payments; b app.outside_bills;
          BEGIN
            SELECT * INTO p FROM app.outside_payments x WHERE x.id = NEW.payment_id FOR UPDATE;
            SELECT * INTO b FROM app.outside_bills x WHERE x.id = NEW.bill_id FOR SHARE; -- so that nobody takes the bill back in between
            -- The number of bills was fixed with the note, and together they are never more than what arrived.
            IF (p.provider_id = app.current_org_id() AND p.noted_by = app.current_user_id() AND p.taken_back_at IS NULL
                AND (SELECT count(*) < p.bills AND COALESCE(sum(o.amount), 0) + NEW.amount <= p.amount FROM app.outside_payment_parts o WHERE o.payment_id = p.id)
                AND b.provider_id = p.provider_id AND b.taken_back_at IS NULL AND EXISTS (SELECT FROM app.outside_records r WHERE r.id = b.record_id AND r.insurer_id = p.insurer_id)) IS NOT TRUE THEN
              RAISE EXCEPTION 'This note cannot change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_outside_payment_part BEFORE INSERT ON app.outside_payment_parts FOR EACH ROW EXECUTE FUNCTION app.guard_outside_payment_part();

        ---------------------------------------------------------------- what the clinic's billing may ask. No initials, no services, no person at the insurer.
        -- Every answer that can be billed, and every bill. A bill stays when its record ends, because the money is still open.
        CREATE FUNCTION app.outside_money() RETURNS TABLE (record_id uuid, insurer_id uuid, insurer varchar, patient_number varchar, service_date date, state varchar, named numeric,
            bill_id uuid, billed numeric, sent_on date, arrived numeric, last_arrived_on date) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT r.id, r.insurer_id, i.name, r.patient_number, r.service_date, r.state, r.amount, b.id, b.amount, b.sent_on, a.arrived, a.last_arrived_on
          FROM app.outside_records r JOIN app.outside_insurers i ON i.id = r.insurer_id LEFT JOIN app.outside_bills b ON b.record_id = r.id AND b.taken_back_at IS NULL
          CROSS JOIN LATERAL (SELECT COALESCE(sum(x.amount), 0) AS arrived, max(p.arrived_on) AS last_arrived_on FROM app.outside_payment_parts x JOIN app.outside_payments p ON p.id = x.payment_id
            WHERE x.bill_id = b.id AND p.taken_back_at IS NULL) a
          WHERE r.provider_id = app.current_org_id() AND app.is_clinic_billing() AND (b.id IS NOT NULL OR (r.answer <> 'No' AND r.state <> 'Ended' AND r.service_date <= app.today())) $$;
        -- The last 12 months. Doubtful and ended records do not count, because nobody knows whether the insurer really said so.
        CREATE FUNCTION app.outside_refusals() RETURNS TABLE (insurer varchar, reason varchar, answers int) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT i.name, r.refusal, count(*)::int FROM app.outside_records r JOIN app.outside_insurers i ON i.id = r.insurer_id
          WHERE r.provider_id = app.current_org_id() AND app.is_clinic_billing() AND r.answer <> 'Yes' AND r.state IN ('Recorded', 'Checked') AND r.answered_at > now() - interval '1 year'
          GROUP BY i.id, i.name, r.refusal ORDER BY i.name, count(*) DESC, r.refusal $$;
        CREATE FUNCTION app.outside_answer_times() RETURNS TABLE (insurer varchar, answers int, median_hours double precision, longest_hours double precision, without_day int) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT i.name, (count(x.hours))::int, percentile_cont(0.5) WITHIN GROUP (ORDER BY x.hours), max(x.hours), (count(*) - count(x.hours))::int
          FROM (SELECT r.insurer_id, (extract(epoch FROM r.answered_at - r.asked_at) / 3600)::double precision AS hours FROM app.outside_records r
            WHERE r.provider_id = app.current_org_id() AND app.is_clinic_billing() AND r.state IN ('Recorded', 'Checked') AND r.answered_at > now() - interval '1 year') x
          JOIN app.outside_insurers i ON i.id = x.insurer_id GROUP BY i.id, i.name ORDER BY i.name $$;
        CREATE FUNCTION app.outside_bill_notes(p_most int) RETURNS TABLE (id uuid, insurer varchar, patient_number varchar, amount numeric, sent_on date, noted_by varchar, noted_at timestamptz,
            taken_back_by varchar, taken_back_at timestamptz, taken_back_reason varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT b.id, i.name, r.patient_number, b.amount, b.sent_on, COALESCE(u.display_name, 'Someone who left'), b.noted_at, CASE WHEN b.taken_back_at IS NOT NULL THEN COALESCE(t.display_name, 'Someone who left') END,
            b.taken_back_at, b.taken_back_reason
          FROM app.outside_bills b JOIN app.outside_records r ON r.id = b.record_id JOIN app.outside_insurers i ON i.id = r.insurer_id
            LEFT JOIN identity.users u ON u.id = b.noted_by LEFT JOIN identity.users t ON t.id = b.taken_back_by
          WHERE b.provider_id = app.current_org_id() AND app.is_clinic_billing() ORDER BY b.sent_on DESC, b.noted_at DESC LIMIT least(p_most, 500) $$;
        CREATE FUNCTION app.outside_payment_notes(p_most int) RETURNS TABLE (id uuid, insurer varchar, amount numeric, arrived_on date, way varchar, reference varchar, noted_by varchar, noted_at timestamptz,
            taken_back_by varchar, taken_back_at timestamptz, taken_back_reason varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT p.id, i.name, p.amount, p.arrived_on, p.way, p.reference, COALESCE(u.display_name, 'Someone who left'), p.noted_at, CASE WHEN p.taken_back_at IS NOT NULL THEN COALESCE(t.display_name, 'Someone who left') END,
            p.taken_back_at, p.taken_back_reason
          FROM app.outside_payments p JOIN app.outside_insurers i ON i.id = p.insurer_id LEFT JOIN identity.users u ON u.id = p.noted_by LEFT JOIN identity.users t ON t.id = p.taken_back_by
          WHERE p.provider_id = app.current_org_id() AND app.is_clinic_billing() ORDER BY p.arrived_on DESC, p.noted_at DESC LIMIT least(p_most, 500) $$;
        CREATE FUNCTION app.outside_payment_lines(p_payments uuid[]) RETURNS TABLE (payment_id uuid, bill_id uuid, patient_number varchar, amount numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT x.payment_id, x.bill_id, r.patient_number, x.amount FROM app.outside_payment_parts x JOIN app.outside_payments p ON p.id = x.payment_id
            JOIN app.outside_bills b ON b.id = x.bill_id JOIN app.outside_records r ON r.id = b.record_id
          WHERE p.provider_id = app.current_org_id() AND app.is_clinic_billing() AND p.id = ANY (p_payments) ORDER BY x.id $$;

        ---------------------------------------------------------------- who may do what
        ALTER TABLE app.outside_bills ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.outside_payments ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.outside_payment_parts ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.outside_bills, app.outside_payments, app.outside_payment_parts TO zubeclaim_app;
        GRANT UPDATE (taken_back_by, taken_back_at, taken_back_reason) ON app.outside_bills, app.outside_payments TO zubeclaim_app;
        CREATE POLICY read_outside_bills ON app.outside_bills FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY note_outside_bills ON app.outside_bills FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY take_back_outside_bills ON app.outside_bills FOR UPDATE TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY read_outside_payments ON app.outside_payments FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY note_outside_payments ON app.outside_payments FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY take_back_outside_payments ON app.outside_payments FOR UPDATE TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_billing()));
        CREATE POLICY read_outside_payment_parts ON app.outside_payment_parts FOR SELECT TO zubeclaim_app USING (payment_id IN (SELECT p.id FROM app.outside_payments p));
        CREATE POLICY add_outside_payment_parts ON app.outside_payment_parts FOR INSERT TO zubeclaim_app WITH CHECK (payment_id IN (SELECT p.id FROM app.outside_payments p));
        REVOKE ALL ON FUNCTION app.guard_outside_bill(), app.guard_outside_payment(), app.guard_outside_payment_part(), app.outside_money(), app.outside_refusals(), app.outside_answer_times(),
          app.outside_bill_notes(int), app.outside_payment_notes(int), app.outside_payment_lines(uuid[]) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.outside_money(), app.outside_refusals(), app.outside_answer_times(), app.outside_bill_notes(int), app.outside_payment_notes(int), app.outside_payment_lines(uuid[]) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
