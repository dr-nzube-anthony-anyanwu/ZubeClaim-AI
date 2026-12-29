using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>Rules the database enforces for insured people, the activity record and the platform operator (ADR-024, ADR-025).</summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229015303_PortalSecurity")]
public sealed class PortalSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        -- Settings may record an old and a new value. Everything else stays without detail.
        ALTER TABLE app.audit_events ADD CONSTRAINT audit_detail_settings_only
          CHECK (detail IS NULL OR action IN ('settings.second_approval_changed', 'organization.status_changed'));

        ---------------------------------------------------------------- insured people
        CREATE FUNCTION app.my_members() RETURNS TABLE (id uuid) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT m.id FROM app.insured_members m WHERE m.user_id = app.current_user_id() $$;

        -- A member no longer reads the working tables: they also hold internal steps. The my_ functions below show the rest.
        ALTER POLICY read_insured_members ON app.insured_members USING (insurer_id = (SELECT app.current_org_id()));
        ALTER POLICY read_enrollments ON app.enrollments USING (insurer_id = (SELECT app.current_org_id()));
        ALTER POLICY read_claims ON app.claims USING (
          provider_id = (SELECT app.current_org_id())
          OR (insurer_id = (SELECT app.current_org_id()) AND state NOT IN ('Draft', 'Cancelled')
              AND ((SELECT app.current_staff_role()) IN ('InsurerAdmin', 'ClaimsReviewer', 'Auditor')
                   OR ((SELECT app.current_staff_role()) = 'SettlementOfficer'
                       AND state IN ('Approved', 'PartiallyApproved', 'SettlementPending', 'SettlementFailed', 'Settled', 'Reversed')))));

        ALTER TABLE app.member_invitations ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON app.member_invitations TO zubeclaim_app;
        CREATE POLICY read_member_invitations ON app.member_invitations FOR SELECT TO zubeclaim_app USING (token_hash = (SELECT app.invitation_hash()));
        CREATE POLICY invite_members ON app.member_invitations FOR INSERT TO zubeclaim_app WITH CHECK (
          insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()) AND invited_by = (SELECT app.current_user_id())
          AND accepted_at IS NULL AND expires_at <= now() + interval '4 days'
          AND EXISTS (SELECT FROM app.insured_members m WHERE m.id = member_id AND m.insurer_id = member_invitations.insurer_id AND m.user_id IS NULL));

        -- An administrator can end a person's access, but never connect somebody.
        GRANT UPDATE (user_id) ON app.insured_members TO zubeclaim_app;
        CREATE POLICY remove_member_account ON app.insured_members FOR UPDATE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()))
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND user_id IS NULL);

        -- Connects the signed-in person to one insurance record: right link, right email, newest invitation, used once.
        CREATE FUNCTION app.join_as_member() RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE i app.member_invitations;
          BEGIN
            SELECT * INTO i FROM app.member_invitations v WHERE v.token_hash = app.invitation_hash() FOR UPDATE;
            IF NOT FOUND OR i.accepted_at IS NOT NULL OR i.expires_at <= now()
                OR EXISTS (SELECT FROM app.member_invitations n WHERE n.member_id = i.member_id AND n.created_at > i.created_at)
                OR NOT EXISTS (SELECT FROM identity.users u WHERE u.id = app.current_user_id() AND u.normalized_email = i.email)
                OR EXISTS (SELECT FROM app.insured_members m WHERE m.insurer_id = i.insurer_id AND m.user_id = app.current_user_id()) THEN
              RETURN false;
            END IF;
            UPDATE app.insured_members m SET user_id = app.current_user_id() WHERE m.id = i.member_id AND m.user_id IS NULL;
            IF NOT FOUND THEN
              RETURN false;
            END IF;
            UPDATE app.member_invitations v SET accepted_at = now() WHERE v.id = i.id;
            INSERT INTO app.audit_events (id, at, actor_id, organization_id, action, subject_id, succeeded, request_id)
              VALUES (gen_random_uuid(), clock_timestamp(), app.current_user_id(), i.insurer_id, 'member.joined', i.member_id, true, 'database');
            RETURN true;
          END $$;

        -- What the insured person sees instead of an internal step.
        CREATE FUNCTION app.member_state(p_state text) RETURNS text LANGUAGE sql IMMUTABLE SET search_path = '' AS
          $$ SELECT CASE p_state WHEN 'AwaitingSecondApproval' THEN 'UnderReview' WHEN 'SettlementFailed' THEN 'SettlementPending' ELSE p_state END $$;
        CREATE FUNCTION app.my_coverage() RETURNS TABLE (enrollment_id uuid, insurer varchar, member_number varchar, member_name varchar, plan_name varchar,
            starts_on date, ends_on date, annual_limit numeric, used numeric) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT e.id, o.display_name, m.member_number, m.display_name, p.name, e.starts_on, e.ends_on, v.annual_limit,
               -- An amount set aside by a decision without its second approval would give that decision away.
               COALESCE((SELECT sum(r.amount) FROM app.benefit_reservations r
                 WHERE r.member_id = m.id AND r.plan_version_id = v.id AND r.released_at IS NULL AND app.is_effective(r.decision_id)), 0)
             FROM app.enrollments e JOIN app.insured_members m ON m.id = e.member_id JOIN app.organizations o ON o.id = m.insurer_id
             JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE m.id IN (SELECT x.id FROM app.my_members() x) $$;
        -- No prices: the price list is between the insurer and its clinics.
        CREATE FUNCTION app.my_services() RETURNS TABLE (enrollment_id uuid, description varchar, is_covered boolean, member_percent numeric, waiting_days int)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT e.id, s.description, s.is_covered, s.member_percent, s.waiting_days
             FROM app.enrollments e JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
             WHERE e.member_id IN (SELECT x.id FROM app.my_members() x) $$;
        CREATE FUNCTION app.my_claims() RETURNS TABLE (id uuid, clinic varchar, insurer varchar, plan_name varchar, service_date date, state text,
            version int, total numeric, clinic_accepted boolean) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT c.id, clinic.display_name, insurer.display_name, p.name, c.service_date, app.member_state(c.state), c.version,
               (SELECT r.total FROM app.claim_revisions r WHERE r.claim_id = c.id AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1),
               c.accepted_at IS NOT NULL
             FROM app.claims c JOIN app.organizations clinic ON clinic.id = c.provider_id JOIN app.organizations insurer ON insurer.id = c.insurer_id
             JOIN app.enrollments e ON e.id = c.enrollment_id JOIN app.plan_versions v ON v.id = e.plan_version_id JOIN app.plans p ON p.id = v.plan_id
             WHERE c.state NOT IN ('Draft', 'Cancelled') AND c.member_id IN (SELECT x.id FROM app.my_members() x) $$;
        CREATE FUNCTION app.is_my_claim(p_claim uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.my_claims() c WHERE c.id = p_claim) $$;
        CREATE FUNCTION app.my_claim_lines(p_claim uuid) RETURNS TABLE (description varchar, quantity int, amount numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT l.description, l.quantity, l.amount FROM app.claim_lines l WHERE app.is_my_claim(p_claim) AND l.revision_id =
               (SELECT r.id FROM app.claim_revisions r WHERE r.claim_id = p_claim AND r.submitted_at IS NOT NULL ORDER BY r.number DESC LIMIT 1)
             ORDER BY l.position $$;
        CREATE FUNCTION app.my_claim_decisions(p_claim uuid) RETURNS TABLE (number int, outcome varchar, reason varchar, note varchar, submitted numeric,
            allowed numeric, member_pays numeric, insurer_pays numeric, at timestamptz) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT (row_number() OVER (ORDER BY d.round))::int, d.outcome, d.reason, d.note, d.submitted, d.allowed, d.member_pays, d.insurer_pays, COALESCE(k.at, d.decided_at)
             FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
             WHERE d.claim_id = p_claim AND app.is_my_claim(p_claim) AND app.is_effective(d.id) $$;
        CREATE FUNCTION app.my_claim_payments(p_claim uuid) RETURNS TABLE (is_reversal boolean, amount numeric, at timestamptz)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT s.kind = 'Reversal', s.amount, s.completed_at FROM app.settlements s
             WHERE s.claim_id = p_claim AND s.state = 'Paid' AND app.is_my_claim(p_claim) $$;
        CREATE FUNCTION app.my_claim_steps(p_claim uuid) RETURNS TABLE (state text, by_me boolean, at timestamptz)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT x.shown, x.by_member, x.at FROM (
               SELECT app.member_state(h."to") AS shown, h.by_member, h.at, lag(app.member_state(h."to")) OVER (ORDER BY h.at, h.id) AS before
               FROM app.claim_events h WHERE h.claim_id = p_claim AND h."to" <> 'Draft') x
             WHERE app.is_my_claim(p_claim) AND x.shown IS DISTINCT FROM x.before $$;

        -- The member's only change. It cancels the clinic's acceptance, so a new partial approval must be accepted again.
        CREATE FUNCTION app.appeal_my_claim(p_claim uuid, p_version int, p_reason varchar) RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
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
            INSERT INTO app.claim_events (id, claim_id, "from", "to", revision, note, actor_id, by_member, at)
              VALUES (gen_random_uuid(), c.id, c.state, 'AppealPending', c.current_revision, p_reason, app.current_user_id(), true, clock_timestamp());
            INSERT INTO app.notices (id, organization_id, claim_id, state, created_at)
              SELECT gen_random_uuid(), o, c.id, 'AppealPending', clock_timestamp() FROM unnest(ARRAY[c.insurer_id, c.provider_id]) o;
            INSERT INTO app.audit_events (id, at, actor_id, organization_id, action, subject_id, succeeded, request_id)
              VALUES (gen_random_uuid(), clock_timestamp(), app.current_user_id(), c.insurer_id, 'claim.appealed_by_member', c.id, true, 'database');
            RETURN true;
          END $$;

        -- Staff cannot pretend that the member took a step.
        ALTER POLICY add_events ON app.claim_events WITH CHECK (
          actor_id = (SELECT app.current_user_id()) AND NOT by_member AND claim_id IN (SELECT c.id FROM app.claims c));

        CREATE OR REPLACE FUNCTION app.guard_claim_step() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE
            side text := CASE WHEN app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') THEN 'Provider'
                              WHEN app.current_staff_role() = 'ClaimsReviewer' THEN 'Reviewer'
                              WHEN app.current_staff_role() = 'SettlementOfficer' THEN 'Payer'
                              WHEN app.current_staff_role() IS NULL AND EXISTS (SELECT FROM app.my_members() m WHERE m.id = OLD.member_id) THEN 'Member' ELSE 'None' END;
            me uuid := app.current_user_id();
            ready boolean := true;
          BEGIN
            IF NEW.version <> OLD.version + 1 THEN
              RAISE EXCEPTION 'The claim was changed by someone else' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.accepted_at IS DISTINCT FROM OLD.accepted_at AND NOT (side = 'Provider' AND OLD.accepted_at IS NULL AND OLD.state = 'PartiallyApproved' AND NEW.state = OLD.state)
              AND NOT (side = 'Member' AND NEW.accepted_at IS NULL AND NEW.state = 'AppealPending') THEN
              RAISE EXCEPTION 'This decision cannot be accepted' USING ERRCODE = 'ZC003';
            END IF;
            IF side = 'Payer' AND (NEW.assigned_to IS DISTINCT FROM OLD.assigned_to OR NEW.current_revision <> OLD.current_revision) THEN
              RAISE EXCEPTION 'Payments do not change the review' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.state = OLD.state THEN
              RETURN NEW;
            END IF;
            IF (OLD.state, NEW.state, side) NOT IN (
              ('Draft', 'Submitted', 'Provider'), ('Draft', 'Cancelled', 'Provider'), ('Submitted', 'UnderReview', 'Reviewer'),
              ('UnderReview', 'NeedsInformation', 'Reviewer'), ('NeedsInformation', 'Resubmitted', 'Provider'),
              ('Resubmitted', 'UnderReview', 'Reviewer'), ('UnderReview', 'Approved', 'Reviewer'),
              ('UnderReview', 'PartiallyApproved', 'Reviewer'), ('UnderReview', 'Denied', 'Reviewer'),
              ('PartiallyApproved', 'AppealPending', 'Provider'), ('Denied', 'AppealPending', 'Provider'),
              ('PartiallyApproved', 'AppealPending', 'Member'), ('Denied', 'AppealPending', 'Member'),
              ('AppealPending', 'UnderReview', 'Reviewer'), ('UnderReview', 'AwaitingSecondApproval', 'Reviewer'),
              ('AwaitingSecondApproval', 'Approved', 'Reviewer'), ('AwaitingSecondApproval', 'PartiallyApproved', 'Reviewer'),
              ('AwaitingSecondApproval', 'UnderReview', 'Reviewer'), ('Approved', 'SettlementPending', 'Payer'),
              ('PartiallyApproved', 'SettlementPending', 'Payer'), ('SettlementPending', 'Settled', 'Payer'),
              ('SettlementPending', 'SettlementFailed', 'Payer'), ('SettlementFailed', 'SettlementPending', 'Payer'),
              ('SettlementPending', 'Approved', 'Payer'), ('SettlementPending', 'PartiallyApproved', 'Payer'),
              ('SettlementFailed', 'Approved', 'Payer'), ('SettlementFailed', 'PartiallyApproved', 'Payer'), ('Settled', 'Reversed', 'Payer')) THEN
              RAISE EXCEPTION 'This claim step is not allowed' USING ERRCODE = 'ZC003';
            END IF;

            IF NEW.state IN ('Submitted', 'Resubmitted') THEN
              ready := EXISTS (SELECT FROM app.claim_revisions r WHERE r.claim_id = NEW.id AND r.number = NEW.current_revision AND r.submitted_at IS NOT NULL)
                AND NOT EXISTS (SELECT FROM app.claim_documents d WHERE d.claim_id = NEW.id AND d.scan <> 'Clean');
            ELSIF NEW.state = 'AppealPending' THEN
              ready := side = 'Member' OR OLD.accepted_at IS NULL;
            ELSIF OLD.state = 'UnderReview' AND NEW.state IN ('Approved', 'PartiallyApproved', 'Denied', 'AwaitingSecondApproval') THEN
              ready := EXISTS (SELECT FROM app.claim_decisions d WHERE d.claim_id = NEW.id AND d.decided_by = me
                AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = NEW.id)
                AND CASE WHEN NEW.state = 'AwaitingSecondApproval' THEN d.needs_second_approval ELSE d.outcome = NEW.state AND NOT d.needs_second_approval END);
            ELSIF OLD.state = 'AwaitingSecondApproval' THEN
              ready := EXISTS (SELECT FROM app.claim_decisions d JOIN app.decision_confirmations k ON k.decision_id = d.id
                WHERE d.claim_id = NEW.id AND k.by = me AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = NEW.id)
                  AND CASE WHEN NEW.state = 'UnderReview' THEN NOT k.agreed ELSE k.agreed AND d.outcome = NEW.state END);
            ELSIF OLD.state IN ('Approved', 'PartiallyApproved') AND NEW.state = 'SettlementPending' THEN
              ready := app.is_payable(NEW.id) AND EXISTS (SELECT FROM app.settlements s WHERE s.claim_id = NEW.id AND s.kind = 'Payment' AND s.state = 'Prepared');
            ELSIF NEW.state IN ('Approved', 'PartiallyApproved') THEN
              ready := EXISTS (SELECT FROM app.effective_decision(NEW.id) d WHERE d.outcome = NEW.state)
                AND NOT EXISTS (SELECT FROM app.settlements s WHERE s.claim_id = NEW.id AND s.kind = 'Payment' AND s.state <> 'Cancelled');
            ELSIF NEW.state IN ('SettlementPending', 'SettlementFailed', 'Settled', 'Reversed') THEN
              ready := EXISTS (SELECT FROM app.settlements s WHERE s.claim_id = NEW.id AND s.kind || ' ' || s.state = CASE NEW.state
                WHEN 'SettlementPending' THEN 'Payment Sending' WHEN 'SettlementFailed' THEN 'Payment Failed'
                WHEN 'Settled' THEN 'Payment Paid' ELSE 'Reversal Paid' END);
            END IF;
            IF NOT ready THEN
              RAISE EXCEPTION 'The claim is not ready for this step' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;

        ---------------------------------------------------------------- the platform operator: totals, never records
        CREATE FUNCTION app.platform_organizations() RETURNS TABLE (id uuid, name varchar, type varchar, status varchar, created_at timestamptz, staff bigint, claims bigint)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT o.id, o.display_name, o.type, o.status, o.created_at,
               (SELECT count(*) FROM app.staff_memberships m WHERE m.organization_id = o.id AND m.status = 'Active'),
               (SELECT count(*) FROM app.claims c WHERE o.id IN (c.insurer_id, c.provider_id) AND c.state NOT IN ('Draft', 'Cancelled'))
             FROM app.organizations o WHERE app.is_platform_operator() $$;
        CREATE FUNCTION app.platform_health() RETURNS TABLE (sign_ins bigint, refused bigint, resets bigint, unanswered bigint, unscanned bigint)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT (SELECT count(*) FROM app.audit_events a WHERE a.action = 'account.signed_in' AND a.at > now() - interval '1 day'),
               (SELECT count(*) FROM app.audit_events a WHERE a.action = 'account.sign_in_refused' AND a.at > now() - interval '1 day'),
               (SELECT count(*) FROM app.audit_events a WHERE a.action = 'account.sign_in_reset' AND a.at > now() - interval '7 days'),
               (SELECT count(*) FROM app.settlements s WHERE s.state = 'Sending'),
               (SELECT count(*) FROM app.claim_documents d WHERE d.scan = 'Waiting')
             WHERE app.is_platform_operator() $$;

        GRANT UPDATE (status) ON app.organizations TO zubeclaim_app;
        CREATE POLICY suspend_organizations ON app.organizations FOR UPDATE TO zubeclaim_app
          USING ((SELECT app.is_platform_operator()) AND type <> 'Platform') WITH CHECK ((SELECT app.is_platform_operator()) AND type <> 'Platform');
        -- Two different people may change an organization, each only their own part of it.
        CREATE FUNCTION app.guard_organization() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
          BEGIN
            IF current_user = 'zubeclaim_app' AND ((NEW.status <> OLD.status AND NOT app.is_platform_operator())
                OR (NEW.display_name <> OLD.display_name AND OLD.id IS DISTINCT FROM app.current_org_id())) THEN
              RAISE EXCEPTION 'This change is not allowed' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_organization BEFORE UPDATE ON app.organizations FOR EACH ROW EXECUTE FUNCTION app.guard_organization();

        CREATE FUNCTION app.only_administrator(p_organization uuid) RETURNS TABLE (user_id uuid, email varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT m.user_id, u.email FROM app.staff_memberships m JOIN identity.users u ON u.id = m.user_id JOIN app.organizations o ON o.id = m.organization_id
             WHERE app.is_platform_operator() AND o.id = p_organization AND o.type <> 'Platform' AND m.status = 'Active' AND m.role IN ('ProviderAdmin', 'InsurerAdmin')
               AND app.can_reset_sign_in(m.user_id, p_organization)
               AND 1 = (SELECT count(*) FROM app.staff_memberships a WHERE a.organization_id = p_organization AND a.status = 'Active' AND a.role IN ('ProviderAdmin', 'InsurerAdmin')) $$;
        CREATE POLICY operator_adds_reset ON app.sign_in_resets FOR INSERT TO zubeclaim_app WITH CHECK (
          (SELECT app.is_platform_operator()) AND created_by = (SELECT app.current_user_id()) AND used_at IS NULL AND expires_at <= now() + interval '2 hours'
          AND user_id IN (SELECT a.user_id FROM app.only_administrator(organization_id) a));

        REVOKE ALL ON FUNCTION app.my_members(), app.join_as_member(), app.member_state(text), app.my_coverage(), app.my_services(), app.my_claims(), app.is_my_claim(uuid),
          app.my_claim_lines(uuid), app.my_claim_decisions(uuid), app.my_claim_payments(uuid), app.my_claim_steps(uuid), app.appeal_my_claim(uuid, int, varchar),
          app.platform_organizations(), app.platform_health(), app.guard_organization(), app.only_administrator(uuid) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.my_members(), app.join_as_member(), app.my_coverage(), app.my_services(), app.my_claims(),
          app.my_claim_lines(uuid), app.my_claim_decisions(uuid), app.my_claim_payments(uuid), app.my_claim_steps(uuid), app.appeal_my_claim(uuid, int, varchar),
          app.platform_organizations(), app.platform_health(), app.only_administrator(uuid) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
