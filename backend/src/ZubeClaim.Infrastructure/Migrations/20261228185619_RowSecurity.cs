using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Row-level security (docs/07, ADR-016). The API's account owns nothing here. It says who is asking, and these
/// rules decide what that person can reach. With no identity set, every table in "app" looks empty.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261228185619_RowSecurity")]
public sealed class RowSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        REVOKE ALL ON SCHEMA app, identity FROM PUBLIC;
        GRANT USAGE ON SCHEMA app, identity TO zubeclaim_app;

        -- Who is asking. These values live for one transaction.
        CREATE FUNCTION app.current_user_id() RETURNS uuid LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT NULLIF(current_setting('app.user_id', true), '')::uuid $$;
        CREATE FUNCTION app.invitation_hash() RETURNS bytea LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT decode(NULLIF(current_setting('app.invitation_hash', true), ''), 'hex') $$;

        -- The claimed organization counts only if this person really has active access to it.
        -- SECURITY DEFINER lets the check read memberships without the caller being able to.
        CREATE FUNCTION app.current_staff_role() RETURNS text LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT m.role FROM app.staff_memberships m JOIN app.organizations o ON o.id = m.organization_id
             WHERE m.user_id = app.current_user_id() AND m.status = 'Active' AND o.status = 'Active'
               AND m.organization_id = NULLIF(current_setting('app.org_id', true), '')::uuid $$;
        CREATE FUNCTION app.current_org_id() RETURNS uuid LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT NULLIF(current_setting('app.org_id', true), '')::uuid WHERE app.current_staff_role() IS NOT NULL $$;
        CREATE FUNCTION app.is_organization_admin() RETURNS boolean LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT COALESCE(app.current_staff_role() IN ('PlatformOperator', 'ProviderAdmin', 'InsurerAdmin'), false) $$;
        CREATE FUNCTION app.is_platform_operator() RETURNS boolean LANGUAGE sql STABLE SET search_path = '' AS
          $$ SELECT COALESCE(app.current_staff_role() = 'PlatformOperator', false) $$;
        REVOKE ALL ON ALL FUNCTIONS IN SCHEMA app FROM PUBLIC;
        GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA app TO zubeclaim_app;

        ALTER TABLE app.organizations ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.staff_memberships ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.invitations ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.insured_members ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.audit_events ENABLE ROW LEVEL SECURITY;

        -- Organizations: your own, those you belong to, or all (names only) for the platform operator.
        GRANT SELECT, INSERT ON app.organizations TO zubeclaim_app;
        GRANT UPDATE (display_name) ON app.organizations TO zubeclaim_app;
        CREATE POLICY read_organizations ON app.organizations FOR SELECT TO zubeclaim_app USING (
          id = (SELECT app.current_org_id()) OR (SELECT app.is_platform_operator())
          OR id IN (SELECT m.organization_id FROM app.staff_memberships m WHERE m.user_id = (SELECT app.current_user_id()))
          OR id IN (SELECT i.organization_id FROM app.invitations i WHERE i.token_hash = (SELECT app.invitation_hash())));
        CREATE POLICY create_organizations ON app.organizations FOR INSERT TO zubeclaim_app
          WITH CHECK ((SELECT app.is_platform_operator()) AND type <> 'Platform');
        CREATE POLICY rename_own_organization ON app.organizations FOR UPDATE TO zubeclaim_app
          USING (id = (SELECT app.current_org_id()) AND (SELECT app.is_organization_admin()))
          WITH CHECK (id = (SELECT app.current_org_id()));

        -- Staff: created only through a valid invitation, and never changed by the same person.
        GRANT SELECT, INSERT ON app.staff_memberships TO zubeclaim_app;
        GRANT UPDATE (role, status) ON app.staff_memberships TO zubeclaim_app;
        CREATE POLICY read_staff ON app.staff_memberships FOR SELECT TO zubeclaim_app USING (
          organization_id = (SELECT app.current_org_id()) OR user_id = (SELECT app.current_user_id()));
        CREATE POLICY join_by_invitation ON app.staff_memberships FOR INSERT TO zubeclaim_app WITH CHECK (
          user_id = (SELECT app.current_user_id()) AND status = 'Active'
          AND EXISTS (SELECT FROM app.invitations i WHERE i.token_hash = (SELECT app.invitation_hash())
                      AND i.organization_id = staff_memberships.organization_id AND i.role = staff_memberships.role
                      AND i.accepted_at IS NULL AND i.expires_at > now()));
        CREATE POLICY admin_changes_others ON app.staff_memberships FOR UPDATE TO zubeclaim_app
          USING (organization_id = (SELECT app.current_org_id()) AND (SELECT app.is_organization_admin())
                 AND user_id <> (SELECT app.current_user_id()))
          WITH CHECK (organization_id = (SELECT app.current_org_id()));

        -- Invitations: written by administrators, opened by whoever holds the secret link.
        GRANT SELECT, INSERT ON app.invitations TO zubeclaim_app;
        GRANT UPDATE (accepted_at) ON app.invitations TO zubeclaim_app;
        CREATE POLICY read_invitations ON app.invitations FOR SELECT TO zubeclaim_app USING (
          token_hash = (SELECT app.invitation_hash())
          OR (organization_id = (SELECT app.current_org_id()) AND (SELECT app.is_organization_admin())));
        CREATE POLICY create_invitations ON app.invitations FOR INSERT TO zubeclaim_app WITH CHECK (
          invited_by = (SELECT app.current_user_id()) AND accepted_at IS NULL
          AND expires_at <= now() + interval '4 days'
          AND ((organization_id = (SELECT app.current_org_id()) AND (SELECT app.is_organization_admin()))
               OR ((SELECT app.is_platform_operator()) AND role IN ('ProviderAdmin', 'InsurerAdmin'))));
        CREATE POLICY accept_invitation ON app.invitations FOR UPDATE TO zubeclaim_app
          USING (token_hash = (SELECT app.invitation_hash()) AND accepted_at IS NULL AND expires_at > now())
          WITH CHECK (token_hash = (SELECT app.invitation_hash()));

        -- Insured members: their own insurer's staff, or the person themselves. The platform operator sees none.
        GRANT SELECT ON app.insured_members TO zubeclaim_app;
        CREATE POLICY read_insured_members ON app.insured_members FOR SELECT TO zubeclaim_app USING (
          insurer_id = (SELECT app.current_org_id()) OR user_id = (SELECT app.current_user_id()));

        -- Audit: add only. Nobody using the API can change or delete an entry.
        GRANT SELECT, INSERT ON app.audit_events TO zubeclaim_app;
        CREATE POLICY read_audit ON app.audit_events FOR SELECT TO zubeclaim_app USING (
          organization_id = (SELECT app.current_org_id())
          AND ((SELECT app.is_organization_admin()) OR (SELECT app.current_staff_role()) = 'Auditor'));
        CREATE POLICY add_audit ON app.audit_events FOR INSERT TO zubeclaim_app WITH CHECK (
          actor_id IS NOT DISTINCT FROM (SELECT app.current_user_id())
          AND (organization_id IS NULL OR organization_id = (SELECT app.current_org_id())));

        -- Accounts are not owned by one organization; the API needs them to sign people in.
        GRANT SELECT, INSERT, UPDATE ON identity.users, identity.sessions TO zubeclaim_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON identity.user_tokens TO zubeclaim_app;
        GRANT SELECT ON identity.user_claims, identity.user_logins TO zubeclaim_app;
        GRANT SELECT, INSERT ON identity.data_protection_keys TO zubeclaim_app;
        GRANT USAGE ON ALL SEQUENCES IN SCHEMA identity TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Row security is not removed automatically. Restore a backup or add a new migration.");
}
