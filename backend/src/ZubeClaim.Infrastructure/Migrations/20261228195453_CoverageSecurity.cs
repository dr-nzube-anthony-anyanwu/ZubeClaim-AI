using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>Rules the database enforces for plans, contracts, enrollment, eligibility and sign-in resets (ADR-018, ADR-019).</summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261228195453_CoverageSecurity")]
public sealed class CoverageSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        -- Existing fictional members get a fictional birth date. New ones must always supply it.
        -- (The database driver stores .NET's smallest date as "-infinity".)
        UPDATE app.insured_members SET date_of_birth = DATE '1990-01-01' + (right(member_number, 4)::int - 1)
          WHERE date_of_birth < DATE '1900-01-01' AND member_number ~ '^SYN-MEM-[0-9]{4}$';
        UPDATE app.insured_members SET date_of_birth = DATE '1990-01-01' WHERE date_of_birth < DATE '1900-01-01';
        ALTER TABLE app.insured_members ALTER COLUMN date_of_birth DROP DEFAULT,
          ADD CONSTRAINT insured_members_birth_date CHECK (date_of_birth BETWEEN DATE '1900-01-01' AND DATE '2200-01-01');

        CREATE FUNCTION app.today() RETURNS date LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT (now() AT TIME ZONE 'Africa/Lagos')::date $$;
        CREATE FUNCTION app.is_insurer_admin() RETURNS boolean LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT COALESCE(app.current_staff_role() = 'InsurerAdmin', false) $$;

        -- Overlapping dates are impossible, even when two people save at the same moment.
        CREATE EXTENSION IF NOT EXISTS btree_gist WITH SCHEMA app;
        ALTER TABLE app.plan_versions ADD CONSTRAINT plan_versions_dates CHECK (ends_on >= starts_on AND annual_limit >= 0),
          ADD CONSTRAINT plan_versions_no_overlap EXCLUDE USING gist
            (plan_id app.gist_uuid_ops WITH OPERATOR(pg_catalog.=), daterange(starts_on, ends_on, '[]') WITH OPERATOR(pg_catalog.&&)) WHERE (status = 'Published');
        ALTER TABLE app.provider_contracts ADD CONSTRAINT provider_contracts_dates CHECK (ends_on IS NULL OR ends_on >= starts_on),
          ADD CONSTRAINT provider_contracts_no_overlap EXCLUDE USING gist
            (insurer_id app.gist_uuid_ops WITH OPERATOR(pg_catalog.=), provider_id app.gist_uuid_ops WITH OPERATOR(pg_catalog.=), daterange(starts_on, ends_on, '[]') WITH OPERATOR(pg_catalog.&&));
        ALTER TABLE app.enrollments ADD CONSTRAINT enrollments_dates CHECK (ends_on >= starts_on),
          ADD CONSTRAINT enrollments_no_overlap EXCLUDE USING gist
            (member_id app.gist_uuid_ops WITH OPERATOR(pg_catalog.=), daterange(starts_on, ends_on, '[]') WITH OPERATOR(pg_catalog.&&));
        ALTER TABLE app.plan_services ADD CONSTRAINT plan_services_values
          CHECK (price >= 0 AND member_percent BETWEEN 0 AND 100 AND waiting_days BETWEEN 0 AND 730);

        -- Published means final, for everyone, including the account that owns the tables.
        CREATE FUNCTION app.keep_published_version() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
          BEGIN
            IF OLD.status = 'Published' THEN
              RAISE EXCEPTION 'A published version is final' USING ERRCODE = 'ZC001';
            END IF;
            RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
          END $$;
        CREATE TRIGGER keep_published BEFORE UPDATE OR DELETE ON app.plan_versions
          FOR EACH ROW EXECUTE FUNCTION app.keep_published_version();
        CREATE FUNCTION app.keep_published_services() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE version uuid;
          BEGIN
            FOREACH version IN ARRAY CASE TG_OP WHEN 'INSERT' THEN ARRAY[NEW.plan_version_id]
                WHEN 'DELETE' THEN ARRAY[OLD.plan_version_id] ELSE ARRAY[OLD.plan_version_id, NEW.plan_version_id] END LOOP
              -- The lock makes "add a service" and "publish" wait for each other.
              PERFORM FROM app.plan_versions v WHERE v.id = version AND v.status = 'Draft' FOR SHARE;
              IF NOT FOUND THEN
                RAISE EXCEPTION 'A published version is final' USING ERRCODE = 'ZC001';
              END IF;
            END LOOP;
            RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
          END $$;
        CREATE TRIGGER keep_published BEFORE INSERT OR UPDATE OR DELETE ON app.plan_services
          FOR EACH ROW EXECUTE FUNCTION app.keep_published_services();

        ALTER TABLE app.plans ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.plan_versions ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.plan_services ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.provider_contracts ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.enrollments ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.eligibility_checks ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.sign_in_resets ENABLE ROW LEVEL SECURITY;

        -- Plans, versions and prices: read by the insurer's staff, written by its administrator.
        GRANT SELECT, INSERT ON app.plans, app.plan_versions, app.plan_services TO zubeclaim_app;
        GRANT UPDATE (status, published_at) ON app.plan_versions TO zubeclaim_app;
        GRANT DELETE ON app.plan_services TO zubeclaim_app;
        CREATE POLICY read_plans ON app.plans FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()));
        CREATE POLICY add_plans ON app.plans FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()));
        CREATE POLICY read_versions ON app.plan_versions FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()));
        CREATE POLICY add_versions ON app.plan_versions FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()) AND status = 'Draft'
            AND EXISTS (SELECT FROM app.plans p WHERE p.id = plan_id AND p.insurer_id = plan_versions.insurer_id));
        CREATE POLICY publish_versions ON app.plan_versions FOR UPDATE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()))
          WITH CHECK (insurer_id = (SELECT app.current_org_id()));
        CREATE POLICY read_services ON app.plan_services FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()));
        CREATE POLICY add_services ON app.plan_services FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin())
            AND EXISTS (SELECT FROM app.plan_versions v WHERE v.id = plan_version_id AND v.insurer_id = plan_services.insurer_id));
        CREATE POLICY remove_services ON app.plan_services FOR DELETE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()));

        -- Contracts: seen by both sides, written by the insurer's administrator.
        GRANT SELECT, INSERT ON app.provider_contracts TO zubeclaim_app;
        GRANT UPDATE (ends_on) ON app.provider_contracts TO zubeclaim_app;
        CREATE FUNCTION app.is_active_provider(p_provider uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.organizations o WHERE o.id = p_provider AND o.type = 'Provider' AND o.status = 'Active') $$;
        CREATE POLICY read_contracts ON app.provider_contracts FOR SELECT TO zubeclaim_app USING (
          insurer_id = (SELECT app.current_org_id()) OR provider_id = (SELECT app.current_org_id()));
        CREATE POLICY add_contracts ON app.provider_contracts FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()) AND app.is_active_provider(provider_id));
        CREATE POLICY end_contracts ON app.provider_contracts FOR UPDATE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()))
          WITH CHECK (insurer_id = (SELECT app.current_org_id()));

        -- Names only: insurers may look up providers; contract partners may see each other's name.
        CREATE FUNCTION app.provider_directory() RETURNS TABLE (id uuid, name varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT o.id, o.display_name FROM app.organizations o
             WHERE app.is_insurer_admin() AND o.type = 'Provider' AND o.status = 'Active' $$;
        CREATE FUNCTION app.contract_partners() RETURNS TABLE (id uuid, name varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT DISTINCT o.id, o.display_name FROM app.provider_contracts c JOIN app.organizations o ON o.id <> app.current_org_id()
               AND o.id IN (c.insurer_id, c.provider_id)
             WHERE app.current_org_id() IN (c.insurer_id, c.provider_id) $$;

        -- Members and enrollment: the insurer's administrator adds them. Providers cannot read either table.
        GRANT INSERT ON app.insured_members TO zubeclaim_app;
        CREATE POLICY add_insured_members ON app.insured_members FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()) AND user_id IS NULL);
        GRANT SELECT, INSERT ON app.enrollments TO zubeclaim_app;
        GRANT UPDATE (ends_on) ON app.enrollments TO zubeclaim_app;
        CREATE POLICY read_enrollments ON app.enrollments FOR SELECT TO zubeclaim_app USING (
          insurer_id = (SELECT app.current_org_id())
          OR member_id IN (SELECT m.id FROM app.insured_members m WHERE m.user_id = (SELECT app.current_user_id())));
        CREATE POLICY add_enrollments ON app.enrollments FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin())
            AND EXISTS (SELECT FROM app.insured_members m WHERE m.id = member_id AND m.insurer_id = enrollments.insurer_id)
            AND EXISTS (SELECT FROM app.plan_versions v WHERE v.id = plan_version_id AND v.insurer_id = enrollments.insurer_id
              AND v.status = 'Published' AND enrollments.starts_on >= v.starts_on AND enrollments.ends_on <= v.ends_on));
        CREATE POLICY end_enrollments ON app.enrollments FOR UPDATE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()))
          WITH CHECK (insurer_id = (SELECT app.current_org_id()));

        -- The only way a provider learns about coverage: one person, named by number AND birth date,
        -- and only while it has a contract. A wrong detail returns no row at all.
        CREATE FUNCTION app.has_contract_today(p_insurer uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.provider_contracts c JOIN app.organizations o ON o.id = c.insurer_id AND o.status = 'Active'
             WHERE c.insurer_id = p_insurer AND c.provider_id = app.current_org_id()
               AND app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk')
               AND app.today() BETWEEN c.starts_on AND COALESCE(c.ends_on, 'infinity')) $$;
        CREATE FUNCTION app.coverage_facts(p_insurer uuid, p_number varchar, p_born date, p_date date, p_code varchar)
          RETURNS TABLE (contract_starts_on date, contract_ends_on date, enrollment_id uuid, enrolled_from date, enrolled_to date,
            first_enrolled_on date, plan_name varchar, plan_starts_on date, plan_ends_on date,
            is_covered boolean, price numeric, member_percent numeric, waiting_days int)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT c.starts_on, c.ends_on, e.id, e.starts_on, e.ends_on,
            -- Waiting periods count from the start of unbroken enrollment, so a renewal does not restart them.
            (WITH RECURSIVE unbroken AS (
               SELECT e.starts_on AS starts_on
               UNION SELECT earlier.starts_on FROM app.enrollments earlier JOIN unbroken u ON earlier.member_id = m.id AND earlier.ends_on = u.starts_on - 1)
             SELECT min(u.starts_on) FROM unbroken u),
            p.name, v.starts_on, v.ends_on, s.is_covered, s.price, s.member_percent, s.waiting_days
          FROM app.insured_members m
          LEFT JOIN app.provider_contracts c ON c.insurer_id = m.insurer_id AND c.provider_id = app.current_org_id()
            AND p_date BETWEEN c.starts_on AND COALESCE(c.ends_on, 'infinity')
          LEFT JOIN app.enrollments e ON e.member_id = m.id AND p_date BETWEEN e.starts_on AND e.ends_on
          LEFT JOIN app.plan_versions v ON v.id = e.plan_version_id AND v.status = 'Published'
          LEFT JOIN app.plans p ON p.id = v.plan_id
          LEFT JOIN app.plan_services s ON s.plan_version_id = v.id AND s.code = p_code
          WHERE app.has_contract_today(p_insurer) AND m.insurer_id = p_insurer AND m.member_number = p_number AND m.date_of_birth = p_born $$;

        GRANT SELECT, INSERT ON app.eligibility_checks TO zubeclaim_app;
        CREATE POLICY read_checks ON app.eligibility_checks FOR SELECT TO zubeclaim_app USING (provider_id = (SELECT app.current_org_id()));
        CREATE POLICY add_checks ON app.eligibility_checks FOR INSERT TO zubeclaim_app WITH CHECK (
          provider_id = (SELECT app.current_org_id()) AND checked_by = (SELECT app.current_user_id()) AND app.has_contract_today(insurer_id));

        -- Sign-in reset: refused for anyone who also belongs somewhere else, or is an insured member.
        -- Otherwise one organization's administrator could take over an account that reaches another's data.
        CREATE FUNCTION app.can_reset_sign_in(p_user uuid, p_organization uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.staff_memberships m JOIN app.organizations o ON o.id = m.organization_id
               WHERE m.user_id = p_user AND m.organization_id = p_organization AND m.status = 'Active' AND o.status = 'Active')
             AND NOT EXISTS (SELECT FROM app.staff_memberships m WHERE m.user_id = p_user AND m.organization_id <> p_organization)
             AND NOT EXISTS (SELECT FROM app.insured_members i WHERE i.user_id = p_user) $$;
        CREATE FUNCTION app.reset_target() RETURNS TABLE (id uuid, user_id uuid, organization_id uuid) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT r.id, r.user_id, r.organization_id FROM app.sign_in_resets r
             WHERE r.token_hash = app.invitation_hash() AND r.used_at IS NULL AND r.expires_at > now()
               AND app.can_reset_sign_in(r.user_id, r.organization_id) $$;
        GRANT SELECT, INSERT ON app.sign_in_resets TO zubeclaim_app;
        GRANT UPDATE (used_at) ON app.sign_in_resets TO zubeclaim_app;
        CREATE POLICY read_reset ON app.sign_in_resets FOR SELECT TO zubeclaim_app USING (token_hash = (SELECT app.invitation_hash()));
        CREATE POLICY add_reset ON app.sign_in_resets FOR INSERT TO zubeclaim_app WITH CHECK (
          organization_id = (SELECT app.current_org_id()) AND (SELECT app.is_organization_admin())
          AND created_by = (SELECT app.current_user_id()) AND user_id <> (SELECT app.current_user_id())
          AND used_at IS NULL AND expires_at <= now() + interval '2 hours' AND app.can_reset_sign_in(user_id, organization_id));
        CREATE POLICY use_reset ON app.sign_in_resets FOR UPDATE TO zubeclaim_app
          USING (token_hash = (SELECT app.invitation_hash()) AND used_at IS NULL AND expires_at > now())
          WITH CHECK (token_hash = (SELECT app.invitation_hash()));

        REVOKE ALL ON FUNCTION app.today(), app.is_insurer_admin(), app.keep_published_version(), app.keep_published_services(),
          app.is_active_provider(uuid), app.provider_directory(), app.contract_partners(), app.has_contract_today(uuid),
          app.coverage_facts(uuid, varchar, date, date, varchar), app.can_reset_sign_in(uuid, uuid), app.reset_target() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.today(), app.is_insurer_admin(), app.is_active_provider(uuid), app.provider_directory(),
          app.contract_partners(), app.has_contract_today(uuid), app.coverage_facts(uuid, varchar, date, date, varchar),
          app.can_reset_sign_in(uuid, uuid), app.reset_target() TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
