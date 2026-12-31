using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Answers of insurers outside ZubeClaim, as one clinic wrote them down (ADR-039). Only that clinic reads them, facts never change,
/// and nobody checks their own record. No table here points to a claim, a decision or a payment.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261231054237_OutsideSecurity")]
public sealed class OutsideSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        -- Exactly 11 digits, also with single spaces or dashes, look like a national or a phone number. Our own codes come only from insurers on ZubeClaim.
        CREATE FUNCTION app.outside_text_ok(p_text text) RETURNS boolean LANGUAGE sql IMMUTABLE SET search_path = '' AS $$
          SELECT p_text IS NULL OR (p_text !~ '(?<![0-9])(?<![0-9][ -])[0-9]([ -]?[0-9]){10}(?![ -]?[0-9])' AND lower(regexp_replace(p_text, '[^A-Za-z0-9]', '', 'g')) NOT LIKE '%demoauth%') $$;
        ALTER TABLE app.outside_insurers ADD CONSTRAINT outside_insurers_rules CHECK (name LIKE 'ZC-Fictional _%' AND app.outside_text_ok(name));
        CREATE UNIQUE INDEX outside_insurers_once ON app.outside_insurers (provider_id, lower(name)) WHERE closed_at IS NULL;
        ALTER TABLE app.outside_records ADD CONSTRAINT outside_records_rules CHECK (answer IN ('Yes', 'Partly', 'No') AND way IN ('Telephone', 'Email', 'Letter', 'Portal')
            AND state IN ('Recorded', 'Checked', 'Doubted', 'Ended') AND services BETWEEN 1 AND 20 AND patient_number ~ '^(?=.*[0-9])[A-Za-z0-9/-]{1,30}$' AND initials ~ '^[A-Z]{1,4}$'
            AND amount >= 0 AND (answer = 'No') = (amount = 0) AND (answer = 'No') = (valid_until IS NULL)
            AND (state = 'Checked') = (checked_how IS NOT NULL) AND (state = 'Checked') = (checked_by IS NOT NULL) AND checked_by IS DISTINCT FROM recorded_by
            AND (checked_how IS NULL OR checked_how IN ('ComparedDocument', 'LookedInPortal', 'CalledBack'))
            AND COALESCE(checked_how = 'CalledBack', false) = (spoke_to IS NOT NULL) AND (spoke_to IS NULL) = (spoke_at IS NULL)
            AND (state IN ('Doubted', 'Ended')) = (reason IS NOT NULL)),
          ADD CONSTRAINT outside_records_text CHECK (app.outside_text_ok(patient_number) AND app.outside_text_ok(answered_by) AND app.outside_text_ok(reference) AND app.outside_text_ok(spoke_to) AND app.outside_text_ok(reason));
        ALTER TABLE app.outside_services ADD CONSTRAINT outside_services_rules CHECK (quantity BETWEEN 1 AND 1000 AND eye IN ('NotStated', 'Right', 'Left', 'Both', 'NotApplicable') AND app.outside_text_ok(description));
        ALTER TABLE app.outside_files ADD CONSTRAINT outside_files_rules CHECK (scan IN ('Waiting', 'Clean', 'Infected') AND size BETWEEN 1 AND 10485760 AND octet_length(sha256) = 32
          AND content_type IN ('application/pdf', 'image/png', 'image/jpeg'));

        -- An insurer with which the clinic has, or had, a contract here. Its answers must come from itself. The clinic learns nothing about other names.
        CREATE FUNCTION app.is_contracted_name(p_name text) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT EXISTS (SELECT FROM app.provider_contracts k JOIN app.organizations o ON o.id = k.insurer_id
            WHERE k.provider_id = app.current_org_id() AND lower(regexp_replace(o.display_name, '[^A-Za-z0-9]', '', 'g')) = lower(regexp_replace(p_name, '[^A-Za-z0-9]', '', 'g'))) $$;
        CREATE FUNCTION app.is_clinic_staff() RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT COALESCE(app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk'), false) $$;

        CREATE FUNCTION app.guard_outside_insurer() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF TG_OP = 'INSERT' AND (NEW.closed_at IS NOT NULL OR app.is_contracted_name(NEW.name)) OR TG_OP = 'UPDATE' AND (OLD.closed_at IS NOT NULL OR NEW.closed_at IS NULL) THEN
              RAISE EXCEPTION 'This insurer cannot be added or changed' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_outside_insurer BEFORE INSERT OR UPDATE ON app.outside_insurers FOR EACH ROW EXECUTE FUNCTION app.guard_outside_insurer();

        CREATE FUNCTION app.guard_outside_record() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE me uuid := app.current_user_id();
          BEGIN
            IF TG_OP = 'INSERT' THEN
              IF (NEW.state = 'Recorded' AND NEW.version = 1 AND NEW.recorded_by = me AND EXISTS (SELECT FROM app.outside_insurers i
                  WHERE i.id = NEW.insurer_id AND i.provider_id = NEW.provider_id AND i.closed_at IS NULL AND NOT app.is_contracted_name(i.name))) IS NOT TRUE THEN
                RAISE EXCEPTION 'This cannot be recorded' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            IF NEW.version <> OLD.version + 1 OR OLD.state = 'Ended' OR (NEW.state = OLD.state AND (OLD.state = 'Checked' OR NEW.reason IS DISTINCT FROM OLD.reason))
                OR (NEW.state <> OLD.state AND (OLD.state, NEW.state) NOT IN (('Recorded', 'Checked'), ('Doubted', 'Checked'), ('Recorded', 'Doubted'), ('Checked', 'Doubted'),
                  ('Recorded', 'Ended'), ('Checked', 'Ended'), ('Doubted', 'Ended'))) THEN
              RAISE EXCEPTION 'This step is not allowed' USING ERRCODE = 'ZC003';
            END IF;
            -- Nobody checks what they wrote down or added themselves, and a document can be compared only if there is a safe one.
            IF NEW.state = 'Checked' AND (NEW.checked_by = me AND NEW.recorded_by <> me AND NOT EXISTS (SELECT FROM app.outside_files f WHERE f.record_id = NEW.id AND f.uploaded_by = me)
                AND (NEW.checked_how <> 'ComparedDocument' OR EXISTS (SELECT FROM app.outside_files f WHERE f.record_id = NEW.id AND f.scan = 'Clean'))) IS NOT TRUE THEN
              RAISE EXCEPTION 'A colleague must check this' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_outside_record BEFORE INSERT OR UPDATE ON app.outside_records FOR EACH ROW EXECUTE FUNCTION app.guard_outside_record();
        CREATE FUNCTION app.write_outside_event() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF TG_OP = 'INSERT' OR NEW.state <> OLD.state THEN
              INSERT INTO app.outside_events (id, record_id, record_version, state, how, spoke_to, spoke_at, reason, actor_id, at)
                VALUES (gen_random_uuid(), NEW.id, NEW.version, NEW.state, NEW.checked_how, NEW.spoke_to, NEW.spoke_at, NEW.reason, app.current_user_id(), clock_timestamp());
            END IF;
            RETURN NULL;
          END $$;
        CREATE TRIGGER write_outside_event AFTER INSERT OR UPDATE ON app.outside_records FOR EACH ROW EXECUTE FUNCTION app.write_outside_event();

        -- The record says how many services it has, so none can be added later. The row rules below keep other clinics out.
        CREATE FUNCTION app.guard_outside_service() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE r app.outside_records;
          BEGIN
            SELECT * INTO r FROM app.outside_records x WHERE x.id = NEW.record_id FOR UPDATE;
            IF (r.recorded_by = app.current_user_id() AND r.version = 1
                AND (SELECT count(*) FROM app.outside_services s WHERE s.record_id = r.id) < r.services) IS NOT TRUE THEN
              RAISE EXCEPTION 'Facts of a record never change' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_outside_service BEFORE INSERT ON app.outside_services FOR EACH ROW EXECUTE FUNCTION app.guard_outside_service();

        CREATE FUNCTION app.guard_outside_file() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE r app.outside_records;
          BEGIN
            IF TG_OP = 'UPDATE' THEN
              IF OLD.scan <> 'Waiting' OR NEW.scan NOT IN ('Clean', 'Infected') THEN
                RAISE EXCEPTION 'A scan result is final' USING ERRCODE = 'ZC003';
              END IF;
              RETURN NEW;
            END IF;
            SELECT * INTO r FROM app.outside_records x WHERE x.id = COALESCE(NEW.record_id, OLD.record_id) FOR UPDATE;
            IF (r.provider_id = app.current_org_id() AND r.state IN ('Recorded', 'Doubted') AND CASE WHEN TG_OP = 'DELETE' THEN OLD.scan <> 'Clean'
                ELSE NEW.scan = 'Waiting' AND NEW.uploaded_by = app.current_user_id() AND (SELECT count(*) FROM app.outside_files f WHERE f.record_id = r.id) < 5 END) IS NOT TRUE THEN
              RAISE EXCEPTION 'This proof cannot be added or taken away' USING ERRCODE = 'ZC003';
            END IF;
            RETURN COALESCE(NEW, OLD);
          END $$;
        CREATE TRIGGER guard_outside_file BEFORE INSERT OR UPDATE OR DELETE ON app.outside_files FOR EACH ROW EXECUTE FUNCTION app.guard_outside_file();

        -- Names of colleagues in the history of one record of the clinic.
        CREATE FUNCTION app.outside_people(p_record uuid) RETURNS TABLE (id uuid, name varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT DISTINCT u.id, u.display_name FROM app.outside_events e JOIN app.outside_records r ON r.id = e.record_id JOIN identity.users u ON u.id = e.actor_id
          WHERE r.id = p_record AND r.provider_id = app.current_org_id() AND app.is_clinic_staff() $$;

        ---------------------------------------------------------------- who may do what
        ALTER TABLE app.outside_insurers ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.outside_records ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.outside_services ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.outside_files ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.outside_events ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.outside_insurers, app.outside_records, app.outside_services, app.outside_files TO zubeclaim_app;
        GRANT SELECT ON app.outside_events TO zubeclaim_app;
        GRANT DELETE ON app.outside_files TO zubeclaim_app;
        GRANT UPDATE (closed_at) ON app.outside_insurers TO zubeclaim_app;
        GRANT UPDATE (state, version, checked_how, checked_by, spoke_to, spoke_at, reason) ON app.outside_records TO zubeclaim_app;
        GRANT UPDATE (scan, scanned_at) ON app.outside_files TO zubeclaim_app;
        CREATE POLICY read_outside_insurers ON app.outside_insurers FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_staff()));
        CREATE POLICY add_outside_insurers ON app.outside_insurers FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id())
          AND (SELECT app.current_staff_role()) = 'ProviderAdmin' AND created_by = (SELECT app.current_user_id()));
        CREATE POLICY close_outside_insurers ON app.outside_insurers FOR UPDATE TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'ProviderAdmin');
        CREATE POLICY read_outside_records ON app.outside_records FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_staff()));
        CREATE POLICY add_outside_records ON app.outside_records FOR INSERT TO zubeclaim_app WITH CHECK (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_staff()));
        CREATE POLICY change_outside_records ON app.outside_records FOR UPDATE TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()) AND (SELECT app.is_clinic_staff()));
        CREATE POLICY read_outside_services ON app.outside_services FOR SELECT TO zubeclaim_app USING (record_id IN (SELECT r.id FROM app.outside_records r));
        CREATE POLICY add_outside_services ON app.outside_services FOR INSERT TO zubeclaim_app WITH CHECK (record_id IN (SELECT r.id FROM app.outside_records r));
        CREATE POLICY read_outside_files ON app.outside_files FOR SELECT TO zubeclaim_app USING (record_id IN (SELECT r.id FROM app.outside_records r));
        CREATE POLICY add_outside_files ON app.outside_files FOR INSERT TO zubeclaim_app WITH CHECK (record_id IN (SELECT r.id FROM app.outside_records r));
        CREATE POLICY scan_outside_files ON app.outside_files FOR UPDATE TO zubeclaim_app USING (record_id IN (SELECT r.id FROM app.outside_records r));
        CREATE POLICY remove_outside_files ON app.outside_files FOR DELETE TO zubeclaim_app USING (record_id IN (SELECT r.id FROM app.outside_records r));
        CREATE POLICY read_outside_events ON app.outside_events FOR SELECT TO zubeclaim_app USING (record_id IN (SELECT r.id FROM app.outside_records r));
        REVOKE ALL ON FUNCTION app.outside_text_ok(text), app.is_contracted_name(text), app.is_clinic_staff(), app.guard_outside_insurer(), app.guard_outside_record(), app.write_outside_event(),
          app.guard_outside_service(), app.guard_outside_file(), app.outside_people(uuid) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.outside_text_ok(text), app.is_contracted_name(text), app.is_clinic_staff(), app.outside_people(uuid) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
