using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Migrations;

/// <summary>
/// Benefits before care (ADR-034): a clinic sees all benefits of one confirmed person, and only after its question is recorded.
/// The person sees their own rest, when a benefit is free again, and which clinics asked.
/// </summary>
[DbContext(typeof(ZubeClaimDbContext))]
[Migration("20261229200925_OverviewSecurity")]
public sealed class OverviewSecurity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        -- What is left of the yearly limit. For people outside the insurer, a decision that waits for its second reviewer is not counted.
        CREATE FUNCTION app.yearly_left(p_member uuid, p_version uuid, p_only_effective boolean) RETURNS numeric LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT greatest(v.annual_limit - COALESCE((SELECT sum(r.amount) FROM app.benefit_reservations r WHERE r.member_id = p_member AND r.plan_version_id = v.id
            AND r.released_at IS NULL AND (NOT p_only_effective OR app.is_effective(r.decision_id))), 0), 0) FROM app.plan_versions v WHERE v.id = p_version $$;

        DROP FUNCTION app.coverage_facts(uuid, varchar, date, date, varchar);
        CREATE FUNCTION app.coverage_facts(p_insurer uuid, p_number varchar, p_born date, p_date date, p_code varchar)
          RETURNS TABLE (contract_starts_on date, contract_ends_on date, enrollment_id uuid, enrolled_from date, enrolled_to date,
            first_enrolled_on date, plan_name varchar, plan_starts_on date, plan_ends_on date,
            is_covered boolean, price numeric, member_percent numeric, waiting_days int,
            member_fixed numeric, benefit_id uuid, units_left int, amount_left numeric, yearly_limit numeric, yearly_left numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT c.starts_on, c.ends_on, e.id, e.starts_on, e.ends_on,
            -- Waiting periods count from the start of unbroken enrollment, so a renewal does not restart them.
            (WITH RECURSIVE unbroken AS (
               SELECT e.starts_on AS starts_on
               UNION SELECT earlier.starts_on FROM app.enrollments earlier JOIN unbroken u ON earlier.member_id = m.id AND earlier.ends_on = u.starts_on - 1)
             SELECT min(u.starts_on) FROM unbroken u),
            p.name, v.starts_on, v.ends_on, s.is_covered, s.price, s.member_percent, s.waiting_days,
            s.member_fixed, s.benefit_id, room.units_left, room.amount_left,
            v.annual_limit, app.yearly_left(m.id, v.id, true)
          FROM app.insured_members m
          LEFT JOIN app.provider_contracts c ON c.insurer_id = m.insurer_id AND c.provider_id = app.current_org_id()
            AND p_date BETWEEN c.starts_on AND COALESCE(c.ends_on, 'infinity')
          LEFT JOIN app.enrollments e ON e.member_id = m.id AND p_date BETWEEN e.starts_on AND e.ends_on
          LEFT JOIN app.plan_versions v ON v.id = e.plan_version_id AND v.status = 'Published'
          LEFT JOIN app.plans p ON p.id = v.plan_id
          LEFT JOIN app.plan_services s ON s.plan_version_id = v.id AND s.code = p_code
          -- A decision that still waits for its second reviewer is a secret, so the clinic's answer does not count it.
          LEFT JOIN LATERAL app.benefit_room(m.id, s.benefit_id, p_date, NULL, true) room ON true
          WHERE app.has_contract_today(p_insurer) AND m.insurer_id = p_insurer AND m.member_number = p_number AND m.date_of_birth = p_born $$;

        -- All services of one person's plan, only for a question for all benefits that this clinic has recorded and that is still valid.
        -- It takes no member number: without the record there is no answer. It says nothing about when or where a benefit was used.
        CREATE FUNCTION app.overview_services(p_check uuid) RETURNS TABLE (code varchar, description varchar, category varchar, is_covered boolean, price numeric, member_percent numeric,
            member_fixed numeric, waiting_days int, benefit_id uuid, benefit varchar, exclusions varchar, units_left int, amount_left numeric)
          LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT s.code, s.description, s.category, s.is_covered, s.price, s.member_percent, s.member_fixed, s.waiting_days, b.id, b.name, b.exclusions, room.units_left, room.amount_left
          FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.plan_services s ON s.plan_version_id = e.plan_version_id
          LEFT JOIN app.plan_benefits b ON b.id = s.benefit_id LEFT JOIN LATERAL app.benefit_room(e.member_id, b.id, k.service_date, NULL, true) room ON true
          WHERE k.id = p_check AND k.service_code IS NULL AND k.outcome = 'Covered' AND k.provider_id = app.current_org_id() AND k.checked_by = app.current_user_id()
            AND k.expires_at > now() AND app.has_contract_today(k.insurer_id) $$;

        ---------------------------------------------------------------- the insured person's own view
        -- Today's rest of each benefit. A used-up one also says from which day a piece is free again: the person's own history, so no secret.
        CREATE FUNCTION app.my_benefits() RETURNS TABLE (enrollment_id uuid, name varchar, amount_limit numeric, amount_left numeric, times int, every_months int, units_left int,
            free_again_on date, exclusions varchar) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT e.id, b.name, b.amount_limit, room.amount_left, b.times, b.every_months, room.units_left,
            CASE WHEN room.units_left = 0 THEN (SELECT min(later.d) FROM (SELECT DISTINCT (u.service_date + make_interval(months => b.every_months))::date AS d FROM app.benefit_uses u
                WHERE u.member_id = e.member_id AND u.insurer_id = b.insurer_id AND u.benefit_code = b.code AND u.released_at IS NULL AND app.is_effective(u.decision_id)) later
              WHERE later.d > app.today() AND (SELECT r.units_left FROM app.benefit_room(e.member_id, b.id, later.d, NULL, true) r) > 0) END,
            b.exclusions
          FROM app.enrollments e JOIN app.plan_benefits b ON b.plan_version_id = e.plan_version_id CROSS JOIN LATERAL app.benefit_room(e.member_id, b.id, app.today(), NULL, true) room
          WHERE e.member_id IN (SELECT x.id FROM app.my_members() x) $$;

        -- Which clinics asked about this person in the last 12 months: names and times, no staff.
        CREATE FUNCTION app.my_cover_checks() RETURNS TABLE (clinic varchar, insurer varchar, at timestamptz, all_benefits boolean) LANGUAGE sql STABLE SECURITY DEFINER SET search_path = '' AS $$
          SELECT p.display_name, i.display_name, k.checked_at, k.service_code IS NULL
          FROM app.eligibility_checks k JOIN app.enrollments e ON e.id = k.enrollment_id JOIN app.organizations p ON p.id = k.provider_id JOIN app.organizations i ON i.id = k.insurer_id
          WHERE e.member_id IN (SELECT x.id FROM app.my_members() x) AND k.checked_at > now() - interval '12 months' ORDER BY k.checked_at DESC LIMIT 200 $$;

        REVOKE ALL ON FUNCTION app.yearly_left(uuid, uuid, boolean), app.coverage_facts(uuid, varchar, date, date, varchar), app.overview_services(uuid), app.my_benefits(), app.my_cover_checks() FROM PUBLIC;
        GRANT EXECUTE ON FUNCTION app.coverage_facts(uuid, varchar, date, date, varchar), app.overview_services(uuid), app.my_benefits(), app.my_cover_checks() TO zubeclaim_app;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Security rules are not removed automatically. Restore a backup or add a new migration.");
}
