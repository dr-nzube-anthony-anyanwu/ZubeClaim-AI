using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Requests for an account (ADR-032). The API's account has no rights on the table: a visitor can only add a request, and
/// only the platform operator can read and answer them, through the functions below.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229161500_AccessRequestSecurity")]
public sealed class AccessRequestSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.access_requests ENABLE ROW LEVEL SECURITY; -- and no policy and no grant: nobody reaches it directly
        ALTER TABLE app.access_requests ADD CONSTRAINT access_requests_shape CHECK (type IN ('Provider', 'Insurer')
          AND state IN ('Waiting', 'Approved', 'Refused', 'Expired') AND (state = 'Waiting') = (decided_at IS NULL)
          AND (state = 'Approved') = (verification IS NOT NULL) AND (state = 'Approved') = (organization_id IS NOT NULL) AND (state = 'Refused') = (refusal IS NOT NULL)
          AND (state IN ('Approved', 'Refused')) = (decided_by IS NOT NULL)
          AND num_nulls(city, contact_name, job_title, email, normalized_email) IN (0, 5) AND (state <> 'Waiting' OR email IS NOT NULL) AND (state <> 'Expired' OR email IS NULL));

        -- Personal details do not stay: 30 days without an answer, or 30 days after one.
        CREATE FUNCTION app.clean_access_requests() RETURNS int LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v_cleaned int;
          BEGIN
            UPDATE app.access_requests r SET city = NULL, contact_name = NULL, job_title = NULL, email = NULL, normalized_email = NULL,
              state = CASE WHEN r.state = 'Waiting' THEN 'Expired' ELSE r.state END, decided_at = COALESCE(r.decided_at, now())
            WHERE r.email IS NOT NULL AND COALESCE(r.decided_at, r.created_at) < now() - interval '30 days';
            GET DIAGNOSTICS v_cleaned = ROW_COUNT;
            RETURN v_cleaned;
          END $$;

        -- A visitor adds a request. A repeated one is not stored again, and the caller is not told, because that would show who asked before.
        CREATE FUNCTION app.request_access(p_type varchar, p_name varchar, p_city varchar, p_contact varchar, p_job varchar, p_email varchar, p_normalized varchar)
          RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            PERFORM pg_advisory_xact_lock(80080002); -- one after the other, so the limit holds
            PERFORM app.clean_access_requests();
            IF (SELECT count(*) FROM app.access_requests r WHERE r.state = 'Waiting') >= 100 THEN
              RETURN false;
            END IF;
            INSERT INTO app.access_requests (id, type, organization_name, city, contact_name, job_title, email, normalized_email, state, created_at)
              SELECT gen_random_uuid(), p_type, p_name, p_city, p_contact, p_job, p_email, p_normalized, 'Waiting', now()
              WHERE NOT EXISTS (SELECT FROM app.access_requests r WHERE r.state = 'Waiting' AND r.normalized_email = p_normalized AND lower(r.organization_name) = lower(p_name));
            RETURN true;
          END $$;

        CREATE FUNCTION app.plain_name(p_name varchar) RETURNS text LANGUAGE sql IMMUTABLE SET search_path = '' AS
          $$ SELECT regexp_replace(lower(p_name), '[^[:alnum:]]', '', 'g') $$;
        -- For the operator: open requests and the newest answers, with an organization of the same or a very similar name.
        CREATE FUNCTION app.access_request_list() RETURNS TABLE (id uuid, type varchar, organization_name varchar, city varchar, contact_name varchar, job_title varchar, email varchar,
            state varchar, created_at timestamptz, decided_at timestamptz, verification varchar, refusal varchar, similar_name varchar)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT r.id, r.type, r.organization_name, r.city, r.contact_name, r.job_title, r.email, r.state, r.created_at, r.decided_at, r.verification, r.refusal,
            CASE WHEN r.state = 'Waiting' AND length(app.plain_name(r.organization_name)) >= 4 THEN (SELECT o.display_name FROM app.organizations o
              WHERE length(app.plain_name(o.display_name)) >= 4 AND (strpos(app.plain_name(o.display_name), app.plain_name(r.organization_name)) > 0
                OR strpos(app.plain_name(r.organization_name), app.plain_name(o.display_name)) > 0) ORDER BY o.created_at LIMIT 1) END
          FROM app.access_requests r WHERE app.is_platform_operator() AND (r.state <> 'Waiting' OR r.created_at >= now() - interval '30 days')
          ORDER BY (r.state = 'Waiting') DESC, CASE WHEN r.state = 'Waiting' THEN r.created_at END, r.decided_at DESC LIMIT 150 $$;

        -- Holds one open request until the end of the transaction, so two people cannot answer it at once.
        CREATE FUNCTION app.hold_access_request(p_id uuid) RETURNS TABLE (type varchar, organization_name varchar, email varchar) LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE r app.access_requests;
          BEGIN
            IF NOT app.is_platform_operator() THEN
              RETURN;
            END IF;
            SELECT * INTO r FROM app.access_requests x WHERE x.id = p_id FOR UPDATE;
            IF NOT FOUND THEN
              RETURN;
            END IF;
            IF r.state <> 'Waiting' OR r.created_at < now() - interval '30 days' THEN
              RAISE EXCEPTION 'This request was already answered' USING ERRCODE = 'ZC003';
            END IF;
            RETURN QUERY SELECT r.type, r.organization_name, r.email;
          END $$;
        CREATE FUNCTION app.approve_access_request(p_id uuid, p_organization uuid, p_verification varchar) RETURNS boolean LANGUAGE sql SECURITY DEFINER SET search_path = '' AS $$
          UPDATE app.access_requests r SET state = 'Approved', decided_at = now(), decided_by = app.current_user_id(), verification = p_verification, organization_id = p_organization
          WHERE app.is_platform_operator() AND r.id = p_id AND r.state = 'Waiting' AND p_verification IN ('CalledPublicNumber', 'MetInPerson', 'OfficialRegister', 'KnownPartner')
            AND EXISTS (SELECT FROM app.organizations o WHERE o.id = p_organization AND o.type = r.type AND o.display_name = r.organization_name
              AND NOT EXISTS (SELECT FROM app.staff_memberships m WHERE m.organization_id = o.id))
            AND NOT EXISTS (SELECT FROM app.access_requests other WHERE other.organization_id = p_organization)
          RETURNING true $$;
        CREATE FUNCTION app.refuse_access_request(p_id uuid, p_refusal varchar) RETURNS boolean LANGUAGE sql SECURITY DEFINER SET search_path = '' AS $$
          UPDATE app.access_requests r SET state = 'Refused', decided_at = now(), decided_by = app.current_user_id(), refusal = p_refusal
          WHERE app.is_platform_operator() AND r.id = p_id AND r.state = 'Waiting' AND p_refusal IN ('CouldNotVerify', 'NotAnEyeCareOrInsuranceOrganization', 'AlreadyHasAccess', 'Incomplete')
          RETURNING true $$;

        -- The operator may invite an administrator only while nobody works in the organization yet, and only for its kind.
        CREATE FUNCTION app.awaits_first_administrator(p_organization uuid, p_role varchar) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT app.is_platform_operator() AND EXISTS (SELECT FROM app.organizations o WHERE o.id = p_organization AND o.status = 'Active'
              AND (o.type, p_role) IN (('Provider', 'ProviderAdmin'), ('Insurer', 'InsurerAdmin')))
            AND NOT EXISTS (SELECT FROM app.staff_memberships m WHERE m.organization_id = p_organization) $$;
        ALTER POLICY create_invitations ON app.invitations WITH CHECK (
          invited_by = (SELECT app.current_user_id()) AND accepted_at IS NULL AND expires_at <= now() + interval '4 days'
          AND ((organization_id = (SELECT app.current_org_id()) AND (SELECT app.is_organization_admin())) OR app.awaits_first_administrator(organization_id, role)));
        -- A new first invitation ends the older ones, for example after a mistyped address.
        CREATE FUNCTION app.end_first_invitations(p_organization uuid) RETURNS void LANGUAGE sql SECURITY DEFINER SET search_path = '' AS $$
          UPDATE app.invitations i SET expires_at = now() WHERE i.organization_id = p_organization AND i.accepted_at IS NULL AND i.expires_at > now()
            AND app.awaits_first_administrator(p_organization, i.role) $$;

        -- How an organization was verified, or why a request was refused, is one word from a fixed list. Still no names or free text.
        ALTER TABLE app.audit_events DROP CONSTRAINT audit_detail_settings_only, ADD CONSTRAINT audit_detail_settings_only CHECK (detail IS NULL
          OR action IN ('settings.second_approval_changed', 'organization.status_changed')
          OR (action = 'organization.created' AND detail IN ('CalledPublicNumber', 'MetInPerson', 'OfficialRegister', 'KnownPartner'))
          OR (action = 'organization.request_refused' AND detail IN ('CouldNotVerify', 'NotAnEyeCareOrInsuranceOrganization', 'AlreadyHasAccess', 'Incomplete')));

        REVOKE ALL ON FUNCTION app.clean_access_requests(), app.request_access(varchar, varchar, varchar, varchar, varchar, varchar, varchar), app.plain_name(varchar), app.access_request_list(),
          app.hold_access_request(uuid), app.approve_access_request(uuid, uuid, varchar), app.refuse_access_request(uuid, varchar), app.awaits_first_administrator(uuid, varchar),
          app.end_first_invitations(uuid) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.request_access(varchar, varchar, varchar, varchar, varchar, varchar, varchar), app.access_request_list(), app.hold_access_request(uuid),
          app.approve_access_request(uuid, uuid, varchar), app.refuse_access_request(uuid, varchar), app.awaits_first_administrator(uuid, varchar), app.end_first_invitations(uuid) TO zubeclaim_app;
        GRANT EXECUTE ON FUNCTION app.clean_access_requests() TO zubeclaim_worker;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
