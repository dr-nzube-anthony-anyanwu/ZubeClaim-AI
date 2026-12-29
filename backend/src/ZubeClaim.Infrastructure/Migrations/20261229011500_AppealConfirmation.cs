using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>After an appeal, nobody who stood behind an earlier decision may confirm or block the new one (ADR-022).</summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229011500_AppealConfirmation")]
public sealed class AppealConfirmation : Migration
{
    // A decision that was sent back never took effect, so its author may still confirm the next one.
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE OR REPLACE FUNCTION app.may_confirm(p_decision uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT app.current_staff_role() = 'ClaimsReviewer' AND EXISTS (
               SELECT FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.insured_members m ON m.id = c.member_id
               WHERE d.id = p_decision AND c.insurer_id = app.current_org_id() AND c.state = 'AwaitingSecondApproval' AND d.needs_second_approval
                 AND d.decided_by <> app.current_user_id() AND m.user_id IS DISTINCT FROM app.current_user_id()
                 AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = c.id)
                 AND NOT EXISTS (SELECT FROM app.claim_decisions e LEFT JOIN app.decision_confirmations k ON k.decision_id = e.id
                   WHERE e.claim_id = c.id AND e.round < d.round AND (NOT e.needs_second_approval OR k.agreed)
                     AND app.current_user_id() IN (e.decided_by, k.by))) $$;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
