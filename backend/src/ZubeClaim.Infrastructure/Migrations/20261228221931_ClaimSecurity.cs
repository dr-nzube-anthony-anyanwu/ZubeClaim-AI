using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>Rules the database enforces for claims (ADR-020). They repeat the C# rules on purpose.</summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261228221931_ClaimSecurity")]
public sealed class ClaimSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.claim_lines ADD CONSTRAINT claim_lines_amount
          CHECK (quantity BETWEEN 1 AND 1000 AND unit_price >= 0 AND amount = quantity * unit_price);
        ALTER TABLE app.claim_decisions ADD CONSTRAINT claim_decisions_amounts
          CHECK (allowed BETWEEN 0 AND submitted AND member_pays >= 0 AND insurer_pays >= 0 AND member_pays + insurer_pays = allowed
            AND outcome = CASE WHEN allowed = 0 THEN 'Denied' WHEN allowed = submitted THEN 'Approved' ELSE 'PartiallyApproved' END);
        ALTER TABLE app.claim_decision_lines ADD CONSTRAINT claim_decision_lines_amounts
          CHECK (member_pays >= 0 AND insurer_pays >= 0 AND member_pays + insurer_pays = allowed);
        ALTER TABLE app.benefit_reservations ADD CONSTRAINT benefit_reservations_amount CHECK (amount >= 0);

        -- A claim moves only along the allowed steps, taken by the right kind of person, one version at a time.
        CREATE FUNCTION app.guard_claim_step() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE side text := CASE WHEN app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') THEN 'Provider'
                                    WHEN app.current_staff_role() = 'ClaimsReviewer' THEN 'Reviewer' ELSE 'None' END;
          BEGIN
            IF NEW.version <> OLD.version + 1 THEN
              RAISE EXCEPTION 'The claim was changed by someone else' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.state <> OLD.state AND (OLD.state, NEW.state, side) NOT IN (
              ('Draft', 'Submitted', 'Provider'), ('Draft', 'Cancelled', 'Provider'), ('Submitted', 'UnderReview', 'Reviewer'),
              ('UnderReview', 'NeedsInformation', 'Reviewer'), ('NeedsInformation', 'Resubmitted', 'Provider'),
              ('Resubmitted', 'UnderReview', 'Reviewer'), ('UnderReview', 'Approved', 'Reviewer'),
              ('UnderReview', 'PartiallyApproved', 'Reviewer'), ('UnderReview', 'Denied', 'Reviewer'),
              ('PartiallyApproved', 'AppealPending', 'Provider'), ('Denied', 'AppealPending', 'Provider'),
              ('AppealPending', 'UnderReview', 'Reviewer')) THEN
              RAISE EXCEPTION 'This claim step is not allowed' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.state <> OLD.state AND NEW.state IN ('Submitted', 'Resubmitted') AND (
                NOT EXISTS (SELECT FROM app.claim_revisions r WHERE r.claim_id = NEW.id AND r.number = NEW.current_revision AND r.submitted_at IS NOT NULL)
                OR EXISTS (SELECT FROM app.claim_documents d WHERE d.claim_id = NEW.id AND d.scan <> 'Clean')) THEN
              RAISE EXCEPTION 'The claim is not ready to submit' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.state <> OLD.state AND NEW.state IN ('Approved', 'PartiallyApproved', 'Denied') AND NOT EXISTS (
                SELECT FROM app.claim_decisions d WHERE d.claim_id = NEW.id AND d.outcome = NEW.state AND d.decided_by = app.current_user_id()
                  AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = NEW.id)) THEN
              RAISE EXCEPTION 'A recorded decision is required' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_step BEFORE UPDATE ON app.claims FOR EACH ROW EXECUTE FUNCTION app.guard_claim_step();

        -- Submitted content is final, for every account.
        CREATE FUNCTION app.keep_submitted_revision() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
          BEGIN
            IF OLD.submitted_at IS NOT NULL THEN
              RAISE EXCEPTION 'Submitted content is final' USING ERRCODE = 'ZC003';
            END IF;
            RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
          END $$;
        CREATE TRIGGER keep_submitted BEFORE UPDATE OR DELETE ON app.claim_revisions FOR EACH ROW EXECUTE FUNCTION app.keep_submitted_revision();
        CREATE FUNCTION app.keep_submitted_content() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v_revision uuid := CASE WHEN TG_OP = 'DELETE' THEN OLD.revision_id ELSE NEW.revision_id END;
          BEGIN
            PERFORM FROM app.claim_revisions r WHERE r.id = v_revision AND r.submitted_at IS NULL FOR SHARE;
            IF NOT FOUND THEN
              RAISE EXCEPTION 'Submitted content is final' USING ERRCODE = 'ZC003';
            END IF;
            RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
          END $$;
        CREATE TRIGGER keep_submitted BEFORE INSERT OR UPDATE OR DELETE ON app.claim_lines FOR EACH ROW EXECUTE FUNCTION app.keep_submitted_content();
        CREATE TRIGGER keep_submitted BEFORE INSERT OR DELETE ON app.claim_documents FOR EACH ROW EXECUTE FUNCTION app.keep_submitted_content();
        CREATE FUNCTION app.scan_once() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
          BEGIN
            IF OLD.scan <> 'Waiting' OR ROW (NEW.id, NEW.claim_id, NEW.revision_id, NEW.sha256, NEW.size) IS DISTINCT FROM ROW (OLD.id, OLD.claim_id, OLD.revision_id, OLD.sha256, OLD.size) THEN
              RAISE EXCEPTION 'A scan result is final' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER scan_once BEFORE UPDATE ON app.claim_documents FOR EACH ROW EXECUTE FUNCTION app.scan_once();

        -- The yearly limit. The lock makes reviewers who approve at the same moment take turns.
        CREATE FUNCTION app.guard_yearly_limit() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v_limit numeric; v_used numeric;
          BEGIN
            PERFORM pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(NEW.member_id::text || NEW.plan_version_id::text, 4));
            SELECT v.annual_limit INTO v_limit FROM app.plan_versions v WHERE v.id = NEW.plan_version_id;
            SELECT COALESCE(sum(r.amount), 0) INTO v_used FROM app.benefit_reservations r
              WHERE r.member_id = NEW.member_id AND r.plan_version_id = NEW.plan_version_id AND r.released_at IS NULL;
            IF v_used + NEW.amount > v_limit THEN
              RAISE EXCEPTION 'The yearly limit would be exceeded' USING ERRCODE = 'ZC002';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_limit BEFORE INSERT ON app.benefit_reservations FOR EACH ROW EXECUTE FUNCTION app.guard_yearly_limit();
        CREATE FUNCTION app.release_once() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
          BEGIN
            IF OLD.released_at IS NOT NULL OR NEW.released_at IS NULL THEN
              RAISE EXCEPTION 'A released amount stays released' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER release_once BEFORE UPDATE ON app.benefit_reservations FOR EACH ROW EXECUTE FUNCTION app.release_once();

        ALTER TABLE app.claims ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_revisions ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_lines ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_documents ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_decisions ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_decision_lines ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.benefit_reservations ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.claim_events ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.notices ENABLE ROW LEVEL SECURITY;

        -- A claim can start only from the clinic's own recent check of a confirmed, enrolled person.
        CREATE FUNCTION app.claimable_check(p_check uuid) RETURNS TABLE (insurer_id uuid, member_id uuid, enrollment_id uuid, service_date date)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT c.insurer_id, e.member_id, e.id, c.service_date FROM app.eligibility_checks c JOIN app.enrollments e ON e.id = c.enrollment_id
             WHERE c.id = p_check AND c.provider_id = app.current_org_id() AND c.expires_at > now() $$;

        -- The clinic sees its claims. The insurer sees them once submitted, and only roles that need them.
        GRANT SELECT, INSERT ON app.claims TO zubeclaim_app;
        GRANT UPDATE (state, current_revision, assigned_to, version) ON app.claims TO zubeclaim_app;
        CREATE POLICY read_claims ON app.claims FOR SELECT TO zubeclaim_app USING (
          provider_id = (SELECT app.current_org_id())
          OR (insurer_id = (SELECT app.current_org_id()) AND state NOT IN ('Draft', 'Cancelled')
              AND ((SELECT app.current_staff_role()) IN ('InsurerAdmin', 'ClaimsReviewer', 'Auditor')
                   OR ((SELECT app.current_staff_role()) = 'SettlementOfficer' AND state IN ('Approved', 'PartiallyApproved'))))
          OR (state NOT IN ('Draft', 'Cancelled') AND member_id IN (SELECT m.id FROM app.insured_members m WHERE m.user_id = (SELECT app.current_user_id()))));
        CREATE POLICY create_claims ON app.claims FOR INSERT TO zubeclaim_app WITH CHECK (
          provider_id = (SELECT app.current_org_id()) AND created_by = (SELECT app.current_user_id())
          AND state = 'Draft' AND assigned_to IS NULL AND version = 1 AND current_revision = 1
          AND EXISTS (SELECT FROM app.claimable_check(eligibility_check_id) k WHERE k.insurer_id = claims.insurer_id
            AND k.member_id = claims.member_id AND k.enrollment_id = claims.enrollment_id AND k.service_date = claims.service_date));
        CREATE POLICY change_claims ON app.claims FOR UPDATE TO zubeclaim_app
          USING (provider_id = (SELECT app.current_org_id())
            OR (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('ClaimsReviewer', 'InsurerAdmin')))
          WITH CHECK (provider_id = (SELECT app.current_org_id())
            OR (insurer_id = (SELECT app.current_org_id())
                AND (((SELECT app.current_staff_role()) = 'ClaimsReviewer' AND (assigned_to IS NULL OR assigned_to = (SELECT app.current_user_id())))
                  OR ((SELECT app.current_staff_role()) = 'InsurerAdmin' AND assigned_to IS NULL))));

        -- Labels the clinic may know without reading members or plans.
        CREATE FUNCTION app.claim_labels() RETURNS TABLE (claim_id uuid, partner varchar, member_number varchar, plan_name varchar)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT c.id, o.display_name, m.member_number, p.name FROM app.claims c
             JOIN app.organizations o ON o.id = CASE WHEN c.provider_id = app.current_org_id() THEN c.insurer_id ELSE c.provider_id END
             JOIN app.insured_members m ON m.id = c.member_id JOIN app.enrollments e ON e.id = c.enrollment_id
             JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE c.provider_id = app.current_org_id() OR (c.insurer_id = app.current_org_id() AND c.state NOT IN ('Draft', 'Cancelled')) $$;

        -- Everything below follows the claim: if you cannot see the claim, you cannot see its parts.
        GRANT SELECT, INSERT ON app.claim_revisions, app.claim_lines, app.claim_documents, app.claim_decisions, app.claim_decision_lines,
          app.benefit_reservations, app.claim_events, app.notices TO zubeclaim_app;
        GRANT UPDATE (note, total, submitted_at, submitted_by) ON app.claim_revisions TO zubeclaim_app;
        GRANT DELETE ON app.claim_lines, app.claim_documents TO zubeclaim_app;
        GRANT UPDATE (scan, scanned_at) ON app.claim_documents TO zubeclaim_app;
        GRANT UPDATE (released_at) ON app.benefit_reservations TO zubeclaim_app;
        GRANT UPDATE (read_at) ON app.notices TO zubeclaim_app;

        CREATE POLICY read_revisions ON app.claim_revisions FOR SELECT TO zubeclaim_app USING (EXISTS (SELECT FROM app.claims c
          WHERE c.id = claim_id AND (c.provider_id = (SELECT app.current_org_id()) OR submitted_at IS NOT NULL)));
        CREATE POLICY add_revisions ON app.claim_revisions FOR INSERT TO zubeclaim_app WITH CHECK (submitted_at IS NULL AND EXISTS (SELECT FROM app.claims c
          WHERE c.id = claim_id AND c.provider_id = (SELECT app.current_org_id()) AND c.current_revision = number AND c.state IN ('Draft', 'NeedsInformation')));
        CREATE POLICY change_revisions ON app.claim_revisions FOR UPDATE TO zubeclaim_app USING (EXISTS (SELECT FROM app.claims c
          WHERE c.id = claim_id AND c.provider_id = (SELECT app.current_org_id())));

        CREATE POLICY read_lines ON app.claim_lines FOR SELECT TO zubeclaim_app USING (revision_id IN (SELECT r.id FROM app.claim_revisions r));
        CREATE POLICY add_lines ON app.claim_lines FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.claim_revisions r JOIN app.claims c ON c.id = r.claim_id
          WHERE r.id = revision_id AND c.provider_id = (SELECT app.current_org_id())));
        CREATE POLICY remove_lines ON app.claim_lines FOR DELETE TO zubeclaim_app USING (EXISTS (SELECT FROM app.claim_revisions r JOIN app.claims c ON c.id = r.claim_id
          WHERE r.id = revision_id AND c.provider_id = (SELECT app.current_org_id())));

        -- Documents can hold medical detail: only the clinic and the insurer's reviewers.
        CREATE POLICY read_documents ON app.claim_documents FOR SELECT TO zubeclaim_app USING (
          revision_id IN (SELECT r.id FROM app.claim_revisions r)
          AND ((SELECT app.current_staff_role()) = 'ClaimsReviewer'
               OR EXISTS (SELECT FROM app.claims c WHERE c.id = claim_id AND c.provider_id = (SELECT app.current_org_id()))));
        CREATE POLICY add_documents ON app.claim_documents FOR INSERT TO zubeclaim_app WITH CHECK (scan = 'Waiting' AND uploaded_by = (SELECT app.current_user_id())
          AND EXISTS (SELECT FROM app.claim_revisions r JOIN app.claims c ON c.id = r.claim_id
            WHERE r.id = revision_id AND c.id = claim_documents.claim_id AND c.provider_id = (SELECT app.current_org_id())));
        CREATE POLICY scan_documents ON app.claim_documents FOR UPDATE TO zubeclaim_app USING (EXISTS (SELECT FROM app.claims c
          WHERE c.id = claim_id AND c.provider_id = (SELECT app.current_org_id())));
        CREATE POLICY remove_documents ON app.claim_documents FOR DELETE TO zubeclaim_app USING (EXISTS (SELECT FROM app.claims c
          WHERE c.id = claim_id AND c.provider_id = (SELECT app.current_org_id())));

        -- Decisions: by the reviewer who holds the claim, never twice by the same person, never about themselves.
        CREATE FUNCTION app.may_decide(p_claim uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT app.current_staff_role() = 'ClaimsReviewer'
             AND EXISTS (SELECT FROM app.claims c JOIN app.insured_members m ON m.id = c.member_id
               WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() AND m.user_id IS DISTINCT FROM app.current_user_id())
             AND NOT EXISTS (SELECT FROM app.claim_decisions d WHERE d.claim_id = p_claim AND d.decided_by = app.current_user_id()) $$;
        CREATE POLICY read_decisions ON app.claim_decisions FOR SELECT TO zubeclaim_app USING (claim_id IN (SELECT c.id FROM app.claims c));
        CREATE POLICY add_decisions ON app.claim_decisions FOR INSERT TO zubeclaim_app WITH CHECK (decided_by = (SELECT app.current_user_id())
          AND app.may_decide(claim_id) AND EXISTS (SELECT FROM app.claims c WHERE c.id = claim_id AND c.state = 'UnderReview' AND c.assigned_to = (SELECT app.current_user_id())));
        CREATE POLICY read_decision_lines ON app.claim_decision_lines FOR SELECT TO zubeclaim_app USING (decision_id IN (SELECT d.id FROM app.claim_decisions d));
        CREATE POLICY add_decision_lines ON app.claim_decision_lines FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.claim_decisions d
          WHERE d.id = decision_id AND d.decided_by = (SELECT app.current_user_id())));

        CREATE POLICY read_reservations ON app.benefit_reservations FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()));
        CREATE POLICY add_reservations ON app.benefit_reservations FOR INSERT TO zubeclaim_app WITH CHECK (insurer_id = (SELECT app.current_org_id())
          AND EXISTS (SELECT FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.enrollments e ON e.id = c.enrollment_id
            WHERE d.id = decision_id AND c.id = benefit_reservations.claim_id AND d.insurer_pays = amount AND d.decided_by = (SELECT app.current_user_id())
              AND e.member_id = benefit_reservations.member_id AND e.plan_version_id = benefit_reservations.plan_version_id));
        CREATE POLICY release_reservations ON app.benefit_reservations FOR UPDATE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'ClaimsReviewer');

        CREATE POLICY read_events ON app.claim_events FOR SELECT TO zubeclaim_app USING (claim_id IN (SELECT c.id FROM app.claims c));
        CREATE POLICY add_events ON app.claim_events FOR INSERT TO zubeclaim_app WITH CHECK (
          actor_id = (SELECT app.current_user_id()) AND claim_id IN (SELECT c.id FROM app.claims c));
        CREATE POLICY read_notices ON app.notices FOR SELECT TO zubeclaim_app USING (organization_id = (SELECT app.current_org_id()));
        CREATE POLICY add_notices ON app.notices FOR INSERT TO zubeclaim_app WITH CHECK (EXISTS (SELECT FROM app.claims c
          WHERE c.id = claim_id AND organization_id IN (c.provider_id, c.insurer_id)));
        CREATE POLICY mark_notices ON app.notices FOR UPDATE TO zubeclaim_app USING (organization_id = (SELECT app.current_org_id()));

        CREATE FUNCTION app.first_enrolled_on(p_enrollment uuid) RETURNS date LANGUAGE sql STABLE SET search_path = '' AS $$
          WITH RECURSIVE unbroken AS (
            SELECT e.member_id, e.starts_on FROM app.enrollments e WHERE e.id = p_enrollment
            UNION SELECT earlier.member_id, earlier.starts_on FROM app.enrollments earlier
              JOIN unbroken u ON earlier.member_id = u.member_id AND earlier.ends_on = u.starts_on - 1)
          SELECT min(u.starts_on) FROM unbroken u $$;

        REVOKE ALL ON FUNCTION app.guard_claim_step(), app.keep_submitted_revision(), app.keep_submitted_content(), app.scan_once(),
          app.guard_yearly_limit(), app.release_once(), app.claimable_check(uuid), app.claim_labels(), app.may_decide(uuid),
          app.first_enrolled_on(uuid) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.claimable_check(uuid), app.claim_labels(), app.may_decide(uuid), app.first_enrolled_on(uuid) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
