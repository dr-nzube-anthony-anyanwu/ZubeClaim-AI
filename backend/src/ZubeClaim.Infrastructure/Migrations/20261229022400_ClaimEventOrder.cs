using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ClaimEventOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "claim_version",
                schema: "app",
                table: "claim_events",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                -- Steps recorded before this change keep the order of their times.
                UPDATE app.claim_events e SET claim_version = o.step
                  FROM (SELECT id, row_number() OVER (PARTITION BY claim_id ORDER BY at, id) AS step FROM app.claim_events) o WHERE o.id = e.id;
                DROP FUNCTION app.my_claim_steps(uuid);
                CREATE FUNCTION app.my_claim_steps(p_claim uuid) RETURNS TABLE (step int, state text, by_me boolean, at timestamptz)
                  LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
                  $$ SELECT x.claim_version, x.shown, x.by_member, x.at FROM (
                       SELECT app.member_state(h."to") AS shown, h.by_member, h.at, h.claim_version, lag(app.member_state(h."to")) OVER (ORDER BY h.claim_version) AS before
                       FROM app.claim_events h WHERE h.claim_id = p_claim AND h."to" <> 'Draft') x
                     WHERE app.is_my_claim(p_claim) AND x.shown IS DISTINCT FROM x.before $$;
                REVOKE ALL ON FUNCTION app.my_claim_steps(uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION app.my_claim_steps(uuid) TO zubeclaim_app;
                CREATE OR REPLACE FUNCTION app.appeal_my_claim(p_claim uuid, p_version int, p_reason varchar) RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
                  DECLARE c app.claims;
                  BEGIN
                    SELECT * INTO c FROM app.claims x WHERE x.id = p_claim AND x.state NOT IN ('Draft', 'Cancelled')
                      AND x.member_id IN (SELECT m.id FROM app.my_members() m) FOR UPDATE;
                    IF NOT FOUND THEN
                      RETURN false;
                    END IF;
                    IF c.version <> p_version OR length(p_reason) NOT BETWEEN 5 AND 1000 THEN
                      RAISE EXCEPTION 'The claim changed' USING ERRCODE = 'ZC003';
                    END IF;
                    UPDATE app.claims x SET state = 'AppealPending', assigned_to = NULL, accepted_at = NULL, version = c.version + 1 WHERE x.id = c.id;
                    INSERT INTO app.claim_events (id, claim_id, claim_version, "from", "to", revision, note, actor_id, by_member, at)
                      VALUES (gen_random_uuid(), c.id, c.version + 1, c.state, 'AppealPending', c.current_revision, p_reason, app.current_user_id(), true, clock_timestamp());
                    INSERT INTO app.notices (id, organization_id, claim_id, state, created_at)
                      SELECT gen_random_uuid(), o, c.id, 'AppealPending', clock_timestamp() FROM unnest(ARRAY[c.insurer_id, c.provider_id]) o;
                    INSERT INTO app.audit_events (id, at, actor_id, organization_id, action, subject_id, succeeded, request_id)
                      VALUES (gen_random_uuid(), clock_timestamp(), app.current_user_id(), c.insurer_id, 'claim.appealed_by_member', c.id, true, 'database');
                    RETURN true;
                  END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "claim_version",
                schema: "app",
                table: "claim_events");
        }
    }
}
