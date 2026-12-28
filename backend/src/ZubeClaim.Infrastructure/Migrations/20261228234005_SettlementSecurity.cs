using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>Rules the database enforces for second approvals, simulated payments and the ledger (ADR-022, ADR-023).</summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261228234005_SettlementSecurity")]
public sealed class SettlementSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE app.settlements ADD CONSTRAINT settlements_shape CHECK (amount > 0 AND attempts >= 0
          AND (kind = 'Reversal') = (reverses_id IS NOT NULL) AND (kind = 'Reversal') = (reason IS NOT NULL)
          AND (state = 'Paid') = (completed_at IS NOT NULL) AND (state = 'Paid') = (reference IS NOT NULL)
          AND (authorized_by IS NULL OR authorized_by <> prepared_by)
          AND (state IN ('Prepared', 'Cancelled') OR authorized_by IS NOT NULL));
        ALTER TABLE app.ledger_entries ADD CONSTRAINT ledger_entries_amount CHECK (amount <> 0);
        ALTER TABLE app.insurer_settings ADD CONSTRAINT insurer_settings_amount CHECK (second_approval_above >= 0);

        ---------------------------------------------------------------- second approval
        CREATE FUNCTION app.second_approval_above(p_insurer uuid) RETURNS numeric LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT COALESCE((SELECT s.second_approval_above FROM app.insurer_settings s WHERE s.insurer_id = p_insurer), 250000.00) $$;
        CREATE FUNCTION app.guard_decision() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF NEW.needs_second_approval <> (NEW.insurer_pays > (SELECT app.second_approval_above(c.insurer_id) FROM app.claims c WHERE c.id = NEW.claim_id)) THEN
              RAISE EXCEPTION 'The second approval rule was not applied' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_decision BEFORE INSERT ON app.claim_decisions FOR EACH ROW EXECUTE FUNCTION app.guard_decision();

        -- The decision that counts: the newest one that needs no second approval or received it.
        CREATE FUNCTION app.effective_decision(p_claim uuid) RETURNS TABLE (id uuid, outcome varchar, insurer_pays numeric, effective_at timestamptz)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT d.id, d.outcome, d.insurer_pays, COALESCE(k.at, d.decided_at) FROM app.claim_decisions d
             LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
             WHERE d.claim_id = p_claim AND (NOT d.needs_second_approval OR k.agreed) ORDER BY d.round DESC LIMIT 1 $$;
        CREATE FUNCTION app.is_payable(p_claim uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.claims c CROSS JOIN LATERAL app.effective_decision(c.id) d
             WHERE c.id = p_claim AND d.insurer_pays > 0 AND d.outcome = c.state
               AND (c.state = 'Approved' OR (c.state = 'PartiallyApproved' AND (c.accepted_at IS NOT NULL OR d.effective_at <= now() - interval '14 days')))) $$;

        -- An appeal goes to someone who neither made nor confirmed an earlier decision.
        CREATE OR REPLACE FUNCTION app.may_decide(p_claim uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT app.current_staff_role() = 'ClaimsReviewer'
             AND EXISTS (SELECT FROM app.claims c JOIN app.insured_members m ON m.id = c.member_id
               WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() AND m.user_id IS DISTINCT FROM app.current_user_id())
             AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
               WHERE d.claim_id = p_claim AND (d.decided_by = app.current_user_id() OR (k.agreed AND k.by = app.current_user_id()))) $$;
        CREATE FUNCTION app.may_confirm(p_decision uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT app.current_staff_role() = 'ClaimsReviewer' AND EXISTS (
               SELECT FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id JOIN app.insured_members m ON m.id = c.member_id
               WHERE d.id = p_decision AND c.insurer_id = app.current_org_id() AND c.state = 'AwaitingSecondApproval' AND d.needs_second_approval
                 AND d.decided_by <> app.current_user_id() AND m.user_id IS DISTINCT FROM app.current_user_id()
                 AND d.round = (SELECT max(x.round) FROM app.claim_decisions x WHERE x.claim_id = c.id)) $$;
        -- Whoever judged the claim, or is the patient, does not handle its payment.
        CREATE FUNCTION app.may_pay(p_claim uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT app.current_staff_role() = 'SettlementOfficer'
             AND EXISTS (SELECT FROM app.claims c JOIN app.insured_members m ON m.id = c.member_id
               WHERE c.id = p_claim AND c.insurer_id = app.current_org_id() AND m.user_id IS DISTINCT FROM app.current_user_id())
             AND NOT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
               WHERE d.claim_id = p_claim AND app.current_user_id() IN (d.decided_by, k.by)) $$;

        CREATE OR REPLACE FUNCTION app.guard_claim_step() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE
            side text := CASE WHEN app.current_staff_role() IN ('ProviderAdmin', 'ProviderClerk') THEN 'Provider'
                              WHEN app.current_staff_role() = 'ClaimsReviewer' THEN 'Reviewer'
                              WHEN app.current_staff_role() = 'SettlementOfficer' THEN 'Payer' ELSE 'None' END;
            me uuid := app.current_user_id();
            ready boolean := true;
          BEGIN
            IF NEW.version <> OLD.version + 1 THEN
              RAISE EXCEPTION 'The claim was changed by someone else' USING ERRCODE = 'ZC003';
            END IF;
            IF NEW.accepted_at IS DISTINCT FROM OLD.accepted_at AND NOT (side = 'Provider' AND OLD.accepted_at IS NULL AND OLD.state = 'PartiallyApproved' AND NEW.state = OLD.state) THEN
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
              ready := OLD.accepted_at IS NULL;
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

        ---------------------------------------------------------------- payments
        CREATE FUNCTION app.guard_settlement() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          BEGIN
            IF TG_OP = 'DELETE' OR ROW (NEW.id, NEW.insurer_id, NEW.provider_id, NEW.claim_id, NEW.decision_id, NEW.kind, NEW.reverses_id, NEW.amount, NEW.reason, NEW.prepared_by, NEW.prepared_at)
                IS DISTINCT FROM ROW (OLD.id, OLD.insurer_id, OLD.provider_id, OLD.claim_id, OLD.decision_id, OLD.kind, OLD.reverses_id, OLD.amount, OLD.reason, OLD.prepared_by, OLD.prepared_at)
              OR (OLD.state, NEW.state) NOT IN (('Prepared', 'Sending'), ('Prepared', 'Cancelled'), ('Sending', 'Paid'), ('Sending', 'Failed'), ('Failed', 'Sending'), ('Failed', 'Cancelled'))
              OR (NEW.state = 'Sending' AND (NEW.authorized_by IS DISTINCT FROM app.current_user_id() OR NEW.attempts <> OLD.attempts + 1 OR NOT app.may_pay(NEW.claim_id)))
              OR (NEW.state <> 'Sending' AND (NEW.authorized_by IS DISTINCT FROM OLD.authorized_by OR NEW.attempts <> OLD.attempts)) THEN
              RAISE EXCEPTION 'This payment step is not allowed' USING ERRCODE = 'ZC003';
            END IF;
            RETURN NEW;
          END $$;
        CREATE TRIGGER guard_settlement BEFORE UPDATE OR DELETE ON app.settlements FOR EACH ROW EXECUTE FUNCTION app.guard_settlement();

        -- Checked when the transaction ends: a paid settlement has exactly two entries, for its exact amount, adding up to zero.
        CREATE FUNCTION app.check_balance() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path = '' AS $$
          DECLARE v_settlement uuid := (to_jsonb(NEW) ->> CASE TG_TABLE_NAME WHEN 'settlements' THEN 'id' ELSE 'settlement_id' END)::uuid;
          BEGIN
            IF NOT EXISTS (SELECT FROM app.settlements s
                JOIN app.ledger_entries cost ON cost.settlement_id = s.id AND cost.account = 'ClaimsCost' AND cost.insurer_id = s.insurer_id
                JOIN app.ledger_entries bank ON bank.settlement_id = s.id AND bank.account = 'SimulatedBank' AND bank.insurer_id = s.insurer_id
                WHERE s.id = v_settlement AND s.state = 'Paid' AND cost.amount = CASE s.kind WHEN 'Payment' THEN s.amount ELSE -s.amount END
                  AND cost.amount + bank.amount = 0 AND (SELECT count(*) FROM app.ledger_entries e WHERE e.settlement_id = s.id) = 2) THEN
              RAISE EXCEPTION 'The ledger does not balance' USING ERRCODE = 'ZC004';
            END IF;
            RETURN NULL;
          END $$;
        CREATE CONSTRAINT TRIGGER paid_is_in_ledger AFTER UPDATE ON app.settlements DEFERRABLE INITIALLY DEFERRED
          FOR EACH ROW WHEN (NEW.state = 'Paid') EXECUTE FUNCTION app.check_balance();
        CREATE CONSTRAINT TRIGGER ledger_balances AFTER INSERT ON app.ledger_entries DEFERRABLE INITIALLY DEFERRED
          FOR EACH ROW EXECUTE FUNCTION app.check_balance();
        CREATE FUNCTION app.keep_entry() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS
          $$ BEGIN RAISE EXCEPTION 'This record is final' USING ERRCODE = 'ZC003'; END $$;
        CREATE TRIGGER keep_entry BEFORE UPDATE OR DELETE ON app.ledger_entries FOR EACH ROW EXECUTE FUNCTION app.keep_entry();
        CREATE TRIGGER keep_entry BEFORE UPDATE OR DELETE ON app.decision_confirmations FOR EACH ROW EXECUTE FUNCTION app.keep_entry();

        ---------------------------------------------------------------- who sees and changes what
        ALTER TABLE app.decision_confirmations ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.settlements ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.ledger_entries ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.reconciliation_runs ENABLE ROW LEVEL SECURITY;
        ALTER TABLE app.insurer_settings ENABLE ROW LEVEL SECURITY;
        GRANT UPDATE (accepted_at) ON app.claims TO zubeclaim_app;
        GRANT SELECT, INSERT ON app.decision_confirmations, app.settlements, app.ledger_entries, app.reconciliation_runs, app.insurer_settings TO zubeclaim_app;
        GRANT UPDATE (state, authorized_by, authorized_at, attempts, reference, completed_at) ON app.settlements TO zubeclaim_app;
        GRANT UPDATE (second_approval_above) ON app.insurer_settings TO zubeclaim_app;

        ALTER POLICY read_claims ON app.claims USING (
          provider_id = (SELECT app.current_org_id())
          OR (insurer_id = (SELECT app.current_org_id()) AND state NOT IN ('Draft', 'Cancelled')
              AND ((SELECT app.current_staff_role()) IN ('InsurerAdmin', 'ClaimsReviewer', 'Auditor')
                   OR ((SELECT app.current_staff_role()) = 'SettlementOfficer'
                       AND state IN ('Approved', 'PartiallyApproved', 'SettlementPending', 'SettlementFailed', 'Settled', 'Reversed'))))
          OR (state NOT IN ('Draft', 'Cancelled') AND member_id IN (SELECT m.id FROM app.insured_members m WHERE m.user_id = (SELECT app.current_user_id()))));
        ALTER POLICY change_claims ON app.claims
          USING (provider_id = (SELECT app.current_org_id())
            OR (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('ClaimsReviewer', 'InsurerAdmin', 'SettlementOfficer')))
          WITH CHECK (provider_id = (SELECT app.current_org_id())
            OR (insurer_id = (SELECT app.current_org_id())
                AND (((SELECT app.current_staff_role()) = 'ClaimsReviewer' AND (assigned_to IS NULL OR assigned_to = (SELECT app.current_user_id()) OR state IN ('Approved', 'PartiallyApproved')))
                  OR ((SELECT app.current_staff_role()) = 'InsurerAdmin' AND assigned_to IS NULL)
                  OR (SELECT app.current_staff_role()) = 'SettlementOfficer')));

        -- The clinic sees a decision only when it counts.
        CREATE FUNCTION app.is_effective(p_decision uuid) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.claim_decisions d LEFT JOIN app.decision_confirmations k ON k.decision_id = d.id
             WHERE d.id = p_decision AND (NOT d.needs_second_approval OR k.agreed)) $$;
        ALTER POLICY read_decisions ON app.claim_decisions USING (EXISTS (SELECT FROM app.claims c WHERE c.id = claim_id
          AND (c.insurer_id = (SELECT app.current_org_id()) OR NOT needs_second_approval OR app.is_effective(claim_decisions.id))));
        CREATE POLICY read_confirmations ON app.decision_confirmations FOR SELECT TO zubeclaim_app USING (EXISTS (
          SELECT FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id WHERE d.id = decision_id AND c.insurer_id = (SELECT app.current_org_id())));
        CREATE POLICY add_confirmations ON app.decision_confirmations FOR INSERT TO zubeclaim_app WITH CHECK (
          by = (SELECT app.current_user_id()) AND app.may_confirm(decision_id));
        ALTER POLICY release_reservations ON app.benefit_reservations
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('ClaimsReviewer', 'SettlementOfficer'));

        CREATE POLICY read_settlements ON app.settlements FOR SELECT TO zubeclaim_app USING (
          (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('SettlementOfficer', 'InsurerAdmin', 'Auditor'))
          OR (provider_id = (SELECT app.current_org_id()) AND state = 'Paid'));
        CREATE FUNCTION app.is_reversible(p_payment uuid, p_claim uuid, p_amount numeric) RETURNS boolean LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS
          $$ SELECT EXISTS (SELECT FROM app.settlements p WHERE p.id = p_payment AND p.kind = 'Payment' AND p.state = 'Paid'
             AND p.claim_id = p_claim AND p.amount = p_amount) $$;
        CREATE POLICY prepare_settlements ON app.settlements FOR INSERT TO zubeclaim_app WITH CHECK (
          insurer_id = (SELECT app.current_org_id()) AND prepared_by = (SELECT app.current_user_id()) AND app.may_pay(claim_id)
          AND state = 'Prepared' AND attempts = 0 AND authorized_by IS NULL
          AND EXISTS (SELECT FROM app.claims c CROSS JOIN LATERAL app.effective_decision(c.id) d
            WHERE c.id = claim_id AND c.insurer_id = settlements.insurer_id AND c.provider_id = settlements.provider_id AND d.id = decision_id AND d.insurer_pays = amount
              AND ((kind = 'Payment' AND app.is_payable(c.id))
                OR (kind = 'Reversal' AND c.state = 'Settled' AND app.is_reversible(reverses_id, c.id, amount)))));
        CREATE POLICY change_settlements ON app.settlements FOR UPDATE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'SettlementOfficer');
        CREATE POLICY read_ledger ON app.ledger_entries FOR SELECT TO zubeclaim_app USING (
          insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('SettlementOfficer', 'InsurerAdmin', 'Auditor'));
        CREATE POLICY add_ledger ON app.ledger_entries FOR INSERT TO zubeclaim_app WITH CHECK (
          insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'SettlementOfficer');
        CREATE POLICY read_runs ON app.reconciliation_runs FOR SELECT TO zubeclaim_app USING (
          insurer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) IN ('SettlementOfficer', 'InsurerAdmin', 'Auditor'));
        CREATE POLICY add_runs ON app.reconciliation_runs FOR INSERT TO zubeclaim_app WITH CHECK (
          insurer_id = (SELECT app.current_org_id()) AND by = (SELECT app.current_user_id()) AND (SELECT app.current_staff_role()) = 'SettlementOfficer');
        CREATE POLICY read_settings ON app.insurer_settings FOR SELECT TO zubeclaim_app USING (insurer_id = (SELECT app.current_org_id()));
        CREATE POLICY add_settings ON app.insurer_settings FOR INSERT TO zubeclaim_app
          WITH CHECK (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()));
        CREATE POLICY change_settings ON app.insurer_settings FOR UPDATE TO zubeclaim_app
          USING (insurer_id = (SELECT app.current_org_id()) AND (SELECT app.is_insurer_admin()));

        ---------------------------------------------------------------- the pretend payment service's own records
        -- A separate schema, because a real service would keep its own books. NO REAL MONEY.
        CREATE SCHEMA paysim;
        REVOKE ALL ON SCHEMA paysim FROM PUBLIC;
        GRANT USAGE ON SCHEMA paysim TO zubeclaim_app;
        CREATE TABLE paysim.payments (key uuid PRIMARY KEY, payer_id uuid NOT NULL, payee_id uuid NOT NULL, kind varchar(40) NOT NULL,
          amount numeric(19, 2) NOT NULL CHECK (amount > 0), reference varchar(40) NOT NULL UNIQUE, created_at timestamptz NOT NULL DEFAULT now());
        CREATE TABLE paysim.refusals (id uuid PRIMARY KEY DEFAULT gen_random_uuid(), key uuid NOT NULL, payer_id uuid NOT NULL, created_at timestamptz NOT NULL DEFAULT now());
        CREATE INDEX ix_refusals_key ON paysim.refusals (key);
        ALTER TABLE paysim.payments ENABLE ROW LEVEL SECURITY;
        ALTER TABLE paysim.refusals ENABLE ROW LEVEL SECURITY;
        GRANT SELECT, INSERT ON paysim.payments, paysim.refusals TO zubeclaim_app;
        CREATE POLICY own_payments ON paysim.payments TO zubeclaim_app USING (payer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'SettlementOfficer');
        CREATE POLICY own_refusals ON paysim.refusals TO zubeclaim_app USING (payer_id = (SELECT app.current_org_id()) AND (SELECT app.current_staff_role()) = 'SettlementOfficer');

        REVOKE ALL ON FUNCTION app.second_approval_above(uuid), app.guard_decision(), app.effective_decision(uuid), app.is_payable(uuid), app.may_confirm(uuid),
          app.may_pay(uuid), app.guard_settlement(), app.check_balance(), app.keep_entry(), app.is_effective(uuid),
          app.is_reversible(uuid, uuid, numeric) FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.second_approval_above(uuid), app.effective_decision(uuid), app.is_payable(uuid), app.may_confirm(uuid),
          app.may_pay(uuid), app.is_effective(uuid), app.is_reversible(uuid, uuid, numeric) TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
