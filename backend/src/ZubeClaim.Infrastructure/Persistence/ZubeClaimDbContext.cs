using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Audit;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Domain.Receipts;
using ZubeClaim.Domain.Settlements;
using ZubeClaim.Domain.Visits;
using ZubeClaim.Domain.Work;
using ZubeClaim.Infrastructure.Assistants;
using ZubeClaim.Infrastructure.Identity;

namespace ZubeClaim.Infrastructure.Persistence;

/// <summary>
/// "identity" holds accounts, which are not owned by one organization. "app" holds organization data and is
/// protected by row-level security: outside an ActorTransaction the database shows none of it.
/// </summary>
public sealed partial class ZubeClaimDbContext(DbContextOptions<ZubeClaimDbContext> options)
    : IdentityUserContext<ApplicationUser, Guid>(options), IDataProtectionKeyContext
{
    public const string AppSchema = "app";
    public const string IdentitySchema = "identity";

    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<StaffMembership> StaffMemberships => Set<StaffMembership>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<InsuredMember> InsuredMembers => Set<InsuredMember>();
    public DbSet<MemberInvitation> MemberInvitations => Set<MemberInvitation>();
    public DbSet<GuardianLink> GuardianLinks => Set<GuardianLink>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<SignInReset> SignInResets => Set<SignInReset>();
    public DbSet<InsurancePlan> Plans => Set<InsurancePlan>();
    public DbSet<PlanVersion> PlanVersions => Set<PlanVersion>();
    public DbSet<PlanService> PlanServices => Set<PlanService>();
    public DbSet<PlanBenefit> PlanBenefits => Set<PlanBenefit>();
    public DbSet<ProviderContract> Contracts => Set<ProviderContract>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<EligibilityCheck> EligibilityChecks => Set<EligibilityCheck>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimAuthorization> ClaimAuthorizations => Set<ClaimAuthorization>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<WorkTask> WorkTasks => Set<WorkTask>();
    public DbSet<VisitLine> VisitLines => Set<VisitLine>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationLine> QuotationLines => Set<QuotationLine>();
    public DbSet<ReceivedPayment> ReceivedPayments => Set<ReceivedPayment>();
    public DbSet<ReceivedPart> ReceivedParts => Set<ReceivedPart>();
    public DbSet<OutsideInsurer> OutsideInsurers => Set<OutsideInsurer>();
    public DbSet<OutsideRecord> OutsideRecords => Set<OutsideRecord>();
    public DbSet<OutsideService> OutsideServices => Set<OutsideService>();
    public DbSet<OutsideFile> OutsideFiles => Set<OutsideFile>();
    public DbSet<OutsideEvent> OutsideEvents => Set<OutsideEvent>();
    public DbSet<OutsideBill> OutsideBills => Set<OutsideBill>();
    public DbSet<OutsidePayment> OutsidePayments => Set<OutsidePayment>();
    public DbSet<OutsidePaymentPart> OutsidePaymentParts => Set<OutsidePaymentPart>();
    public DbSet<ClaimRevision> ClaimRevisions => Set<ClaimRevision>();
    public DbSet<ClaimLine> ClaimLines => Set<ClaimLine>();
    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();
    public DbSet<ClaimDecision> ClaimDecisions => Set<ClaimDecision>();
    public DbSet<ClaimDecisionLine> ClaimDecisionLines => Set<ClaimDecisionLine>();
    public DbSet<BenefitReservation> BenefitReservations => Set<BenefitReservation>();
    public DbSet<BenefitUse> BenefitUses => Set<BenefitUse>();
    public DbSet<ClaimEvent> ClaimEvents => Set<ClaimEvent>();
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<TreatmentAuthorization> Authorizations => Set<TreatmentAuthorization>();
    public DbSet<AuthorizationLine> AuthorizationLines => Set<AuthorizationLine>();
    public DbSet<AuthorizationDecision> AuthorizationDecisions => Set<AuthorizationDecision>();
    public DbSet<AuthorizationDecisionLine> AuthorizationDecisionLines => Set<AuthorizationDecisionLine>();
    public DbSet<AuthorizationConfirmation> AuthorizationConfirmations => Set<AuthorizationConfirmation>();
    public DbSet<AuthorizationHold> AuthorizationHolds => Set<AuthorizationHold>();
    public DbSet<AuthorizationEvent> AuthorizationEvents => Set<AuthorizationEvent>();
    public DbSet<TreatmentNote> TreatmentNotes => Set<TreatmentNote>();
    public DbSet<AuthorizationFile> AuthorizationFiles => Set<AuthorizationFile>();
    public DbSet<AuthorizationWithdrawal> AuthorizationWithdrawals => Set<AuthorizationWithdrawal>();
    public DbSet<DecisionConfirmation> DecisionConfirmations => Set<DecisionConfirmation>();
    public DbSet<Settlement> Settlements => Set<Settlement>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<ReconciliationRun> ReconciliationRuns => Set<ReconciliationRun>();
    public DbSet<InsurerSettings> InsurerSettings => Set<InsurerSettings>();
    public DbSet<ClaimCheck> ClaimChecks => Set<ClaimCheck>();
    public DbSet<ClaimHint> ClaimHints => Set<ClaimHint>();
    public DbSet<HintReview> HintReviews => Set<HintReview>();
    public DbSet<DocumentReading> DocumentReadings => Set<DocumentReading>();
    public DbSet<ReadingValue> ReadingValues => Set<ReadingValue>();
    public DbSet<ReadingCorrection> ReadingCorrections => Set<ReadingCorrection>();
    public DbSet<SummaryJob> SummaryJobs => Set<SummaryJob>();
    public DbSet<ClaimSummary> ClaimSummaries => Set<ClaimSummary>();
    public DbSet<ModelCall> ModelCalls => Set<ModelCall>();
    public DbSet<AccessRequest> AccessRequests => Set<AccessRequest>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.ToTable("users", IdentitySchema);
            user.Property(u => u.DisplayName).HasMaxLength(100);
            user.Property(u => u.LastCodeHash).HasMaxLength(32);
            user.HasIndex(u => u.NormalizedEmail).HasDatabaseName("ux_users_normalized_email").IsUnique();
        });
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims", IdentitySchema);
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins", IdentitySchema);
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens", IdentitySchema);
        builder.Entity<DataProtectionKey>().ToTable("data_protection_keys", IdentitySchema);
        builder.Entity<UserSession>(session =>
        {
            session.ToTable("sessions", IdentitySchema);
            session.Property(s => s.Id).ValueGeneratedNever();
            session.HasIndex(s => s.UserId);
            session.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Organization>(organization =>
        {
            organization.ToTable("organizations", AppSchema);
            organization.Property(o => o.Id).ValueGeneratedNever();
            organization.Property(o => o.DisplayName).HasMaxLength(200);
        });
        builder.Entity<StaffMembership>(membership =>
        {
            membership.ToTable("staff_memberships", AppSchema);
            membership.Property(m => m.Id).ValueGeneratedNever();
            membership.Property(m => m.Duties).HasConversion<int>().HasColumnType("integer");
            membership.HasIndex(m => new { m.UserId, m.OrganizationId }).IsUnique();
            membership.HasIndex(m => m.OrganizationId);
            membership.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
            membership.HasOne<Organization>().WithMany().HasForeignKey(m => m.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Invitation>(invitation =>
        {
            invitation.ToTable("invitations", AppSchema);
            invitation.Property(i => i.Id).ValueGeneratedNever();
            invitation.Property(i => i.Duties).HasConversion<int>().HasColumnType("integer");
            invitation.Property(i => i.Email).HasMaxLength(256);
            invitation.Property(i => i.TokenHash).HasMaxLength(32);
            invitation.HasIndex(i => i.TokenHash).IsUnique();
            invitation.HasIndex(i => i.OrganizationId);
            invitation.HasOne<Organization>().WithMany().HasForeignKey(i => i.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InsuredMember>(member =>
        {
            member.ToTable("insured_members", AppSchema);
            member.Property(m => m.Id).ValueGeneratedNever();
            member.Property(m => m.MemberNumber).HasMaxLength(40);
            member.Property(m => m.DisplayName).HasMaxLength(100);
            member.HasIndex(m => new { m.InsurerId, m.MemberNumber }).IsUnique();
            member.HasIndex(m => m.UserId);
            member.HasIndex(m => new { m.InsurerId, m.UserId }).IsUnique().HasFilter("user_id IS NOT NULL");
            member.HasOne<Organization>().WithMany().HasForeignKey(m => m.InsurerId).OnDelete(DeleteBehavior.Restrict);
            member.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<GuardianLink>(link =>
        {
            link.ToTable("guardian_links", AppSchema);
            link.Property(l => l.Id).ValueGeneratedNever();
            link.HasIndex(l => new { l.ChildId, l.GuardianId }).IsUnique().HasFilter("ended_at IS NULL");
            link.HasIndex(l => l.GuardianUserId);
            link.HasIndex(l => l.InsurerId);
            link.HasOne<Organization>().WithMany().HasForeignKey(l => l.InsurerId).OnDelete(DeleteBehavior.Restrict);
            link.HasOne<InsuredMember>().WithMany().HasForeignKey(l => l.ChildId).OnDelete(DeleteBehavior.Restrict);
            link.HasOne<InsuredMember>().WithMany().HasForeignKey(l => l.GuardianId).OnDelete(DeleteBehavior.Restrict);
            link.HasOne<ApplicationUser>().WithMany().HasForeignKey(l => l.GuardianUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<MemberInvitation>(invitation =>
        {
            invitation.ToTable("member_invitations", AppSchema);
            invitation.Property(i => i.Id).ValueGeneratedNever();
            invitation.Property(i => i.Email).HasMaxLength(256);
            invitation.Property(i => i.TokenHash).HasMaxLength(32);
            invitation.HasIndex(i => i.TokenHash).IsUnique();
            invitation.HasIndex(i => i.InsurerId);
            invitation.HasIndex(i => new { i.MemberId, i.CreatedAt });
            invitation.HasOne<InsuredMember>().WithMany().HasForeignKey(i => i.MemberId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuditEvent>(audit =>
        {
            audit.ToTable("audit_events", AppSchema);
            audit.Property(a => a.Id).ValueGeneratedNever();
            audit.Property(a => a.Action).HasMaxLength(60);
            audit.Property(a => a.RequestId).HasMaxLength(64);
            audit.Property(a => a.Detail).HasMaxLength(100);
            audit.HasIndex(a => new { a.OrganizationId, a.At });
        });

        builder.Entity<SignInReset>(reset =>
        {
            reset.ToTable("sign_in_resets", AppSchema);
            reset.Property(r => r.Id).ValueGeneratedNever();
            reset.Property(r => r.TokenHash).HasMaxLength(32);
            reset.HasIndex(r => r.TokenHash).IsUnique();
            reset.HasOne<Organization>().WithMany().HasForeignKey(r => r.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            reset.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AccessRequest>(request =>
        {
            request.ToTable("access_requests", AppSchema);
            request.Property(r => r.Id).ValueGeneratedNever();
            request.Property(r => r.OrganizationName).HasMaxLength(200);
            request.Property(r => r.City).HasMaxLength(100);
            request.Property(r => r.ContactName).HasMaxLength(100);
            request.Property(r => r.JobTitle).HasMaxLength(100);
            request.Property(r => r.Email).HasMaxLength(256);
            request.Property(r => r.NormalizedEmail).HasMaxLength(256);
            request.HasIndex(r => new { r.State, r.CreatedAt });
            request.HasOne<Organization>().WithMany().HasForeignKey(r => r.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });
        ConfigureCoverage(builder);
        ConfigureClaims(builder);
        ConfigureAuthorizations(builder);
        ConfigureSettlements(builder);
        ConfigureIntelligence(builder);
        ConfigureAssistants(builder);

        foreach (var property in builder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            property.SetColumnName(WordStart().Replace(property.Name, "_$1").ToLowerInvariant());
        }
    }

    private static void ConfigureCoverage(ModelBuilder builder)
    {
        builder.Entity<InsurancePlan>(plan =>
        {
            plan.ToTable("plans", AppSchema);
            plan.Property(p => p.Id).ValueGeneratedNever();
            plan.Property(p => p.Name).HasMaxLength(120);
            plan.HasIndex(p => new { p.InsurerId, p.Name }).IsUnique();
            plan.HasOne<Organization>().WithMany().HasForeignKey(p => p.InsurerId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PlanVersion>(version =>
        {
            version.ToTable("plan_versions", AppSchema);
            version.Property(v => v.Id).ValueGeneratedNever();
            version.Property(v => v.AnnualLimit).HasPrecision(19, 2);
            version.Ignore(v => v.Period);
            version.HasIndex(v => new { v.PlanId, v.Number }).IsUnique();
            version.HasOne<InsurancePlan>().WithMany().HasForeignKey(v => v.PlanId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PlanBenefit>(benefit =>
        {
            benefit.ToTable("plan_benefits", AppSchema);
            benefit.Property(b => b.Id).ValueGeneratedNever();
            benefit.Property(b => b.Code).HasMaxLength(30);
            benefit.Property(b => b.Name).HasMaxLength(80);
            benefit.Property(b => b.Exclusions).HasMaxLength(200);
            benefit.Property(b => b.AmountLimit).HasPrecision(19, 2);
            benefit.Property(b => b.Counting).HasDefaultValue(BenefitCounting.Pieces).HasSentinel(BenefitCounting.Pieces);
            benefit.Property(b => b.IsLarger).HasDefaultValue(false);
            benefit.Property(b => b.Continues).HasDefaultValueSql("'{}'");
            // The larger limit must belong to the same plan version.
            benefit.HasOne<PlanBenefit>().WithMany().HasForeignKey(b => new { b.PlanVersionId, b.LargerId }).HasPrincipalKey(b => new { b.PlanVersionId, b.Id }).OnDelete(DeleteBehavior.Restrict);
            benefit.HasIndex(b => new { b.PlanVersionId, b.Code }).IsUnique();
            benefit.HasOne<PlanVersion>().WithMany().HasForeignKey(b => b.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BenefitUse>(use =>
        {
            use.ToTable("benefit_uses", AppSchema);
            use.Property(u => u.Id).ValueGeneratedNever();
            use.Property(u => u.BenefitCode).HasMaxLength(30);
            use.Property(u => u.Amount).HasPrecision(19, 2);
            use.HasIndex(u => new { u.MemberId, u.InsurerId, u.BenefitCode });
            use.HasIndex(u => u.ClaimId);
            use.HasIndex(u => u.DecisionLineId).IsUnique();
            use.HasOne<PlanBenefit>().WithMany().HasForeignKey(u => u.BenefitId).OnDelete(DeleteBehavior.Restrict);
            use.HasOne<PlanBenefit>().WithMany().HasForeignKey(u => u.LargerId).OnDelete(DeleteBehavior.Restrict);
            use.HasOne<ClaimDecisionLine>().WithMany().HasForeignKey(u => u.DecisionLineId).OnDelete(DeleteBehavior.Restrict);
            use.HasOne<Claim>().WithMany().HasForeignKey(u => u.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PlanService>(service =>
        {
            service.ToTable("plan_services", AppSchema);
            service.Property(s => s.Id).ValueGeneratedNever();
            service.Property(s => s.Code).HasMaxLength(30);
            service.Property(s => s.Description).HasMaxLength(200);
            service.Property(s => s.Price).HasPrecision(19, 2);
            service.Property(s => s.MemberPercent).HasPrecision(5, 2);
            service.Property(s => s.MemberFixed).HasPrecision(19, 2);
            service.Property(s => s.Category).HasDefaultValue(ServiceCategory.Other).HasSentinel(ServiceCategory.Other);
            service.Property(s => s.Part).HasDefaultValue(GlassesPart.None).HasSentinel(GlassesPart.None);
            service.Property(s => s.AsksEye).HasDefaultValue(false);
            // The benefit must belong to the same plan version.
            service.HasOne<PlanBenefit>().WithMany().HasForeignKey(s => new { s.PlanVersionId, s.BenefitId }).HasPrincipalKey(b => new { b.PlanVersionId, b.Id }).OnDelete(DeleteBehavior.Restrict);
            service.HasIndex(s => new { s.PlanVersionId, s.Code }).IsUnique();
            service.HasOne<PlanVersion>().WithMany().HasForeignKey(s => s.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ProviderContract>(contract =>
        {
            contract.ToTable("provider_contracts", AppSchema);
            contract.Property(c => c.Id).ValueGeneratedNever();
            contract.HasIndex(c => new { c.ProviderId, c.InsurerId });
            contract.HasOne<Organization>().WithMany().HasForeignKey(c => c.InsurerId).OnDelete(DeleteBehavior.Restrict);
            contract.HasOne<Organization>().WithMany().HasForeignKey(c => c.ProviderId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Enrollment>(enrollment =>
        {
            enrollment.ToTable("enrollments", AppSchema);
            enrollment.Property(e => e.Id).ValueGeneratedNever();
            enrollment.HasIndex(e => e.MemberId);
            enrollment.HasOne<InsuredMember>().WithMany().HasForeignKey(e => e.MemberId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasOne<PlanVersion>().WithMany().HasForeignKey(e => e.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<EligibilityCheck>(check =>
        {
            check.ToTable("eligibility_checks", AppSchema);
            check.Property(c => c.Id).ValueGeneratedNever();
            check.Property(c => c.ServiceCode).HasMaxLength(30);
            check.Property(c => c.RuleVersion).HasMaxLength(20);
            check.Property(c => c.MemberShare).HasPrecision(19, 2);
            check.HasIndex(c => new { c.ProviderId, c.CheckedAt });
            check.HasOne<Enrollment>().WithMany().HasForeignKey(c => c.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureClaims(ModelBuilder builder)
    {
        builder.Entity<Claim>(claim =>
        {
            claim.ToTable("claims", AppSchema);
            claim.Property(c => c.Id).ValueGeneratedNever();
            claim.Ignore(c => c.ContentIsOpen);
            claim.HasIndex(c => new { c.ProviderId, c.CreationKey }).IsUnique();
            claim.HasIndex(c => new { c.InsurerId, c.State });
            claim.HasOne<Organization>().WithMany().HasForeignKey(c => c.ProviderId).OnDelete(DeleteBehavior.Restrict);
            claim.HasOne<Organization>().WithMany().HasForeignKey(c => c.InsurerId).OnDelete(DeleteBehavior.Restrict);
            claim.HasOne<InsuredMember>().WithMany().HasForeignKey(c => c.MemberId).OnDelete(DeleteBehavior.Restrict);
            claim.HasOne<Enrollment>().WithMany().HasForeignKey(c => c.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
            // A visit has one claim. After a cancelled draft it can have another.
            claim.HasIndex(c => c.VisitId).IsUnique().HasFilter("visit_id IS NOT NULL AND state <> 'Cancelled'");
            claim.HasOne<Visit>().WithMany().HasForeignKey(c => c.VisitId).OnDelete(DeleteBehavior.Restrict);
            claim.HasOne<EligibilityCheck>().WithMany().HasForeignKey(c => c.EligibilityCheckId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimAuthorization>(link =>
        {
            link.ToTable("claim_authorizations", AppSchema);
            link.Property(l => l.Id).ValueGeneratedNever();
            // One authorization, one claim. A cancelled draft gives it back.
            link.HasIndex(l => l.AuthorizationId).IsUnique().HasFilter("ended_at IS NULL");
            link.HasIndex(l => l.ClaimId);
            link.HasOne<Claim>().WithMany().HasForeignKey(l => l.ClaimId).OnDelete(DeleteBehavior.Restrict);
            link.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(l => l.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Visit>(visit =>
        {
            visit.ToTable("visits", AppSchema);
            visit.Property(v => v.Id).ValueGeneratedNever();
            visit.Property(v => v.ReferredBy).HasMaxLength(100);
            visit.Ignore(v => v.LastDay);
            visit.Ignore(v => v.ReferralNote);
            // One open visit for a patient and a day at a clinic, also when two people press at the same moment.
            visit.HasIndex(v => new { v.ProviderId, v.EnrollmentId, v.ServiceDate }).IsUnique().HasFilter("state = 'Open'");
            visit.HasIndex(v => new { v.ProviderId, v.CreatedAt });
            visit.HasOne<Organization>().WithMany().HasForeignKey(v => v.ProviderId).OnDelete(DeleteBehavior.Restrict);
            visit.HasOne<Organization>().WithMany().HasForeignKey(v => v.InsurerId).OnDelete(DeleteBehavior.Restrict);
            visit.HasOne<InsuredMember>().WithMany().HasForeignKey(v => v.MemberId).OnDelete(DeleteBehavior.Restrict);
            visit.HasOne<Enrollment>().WithMany().HasForeignKey(v => v.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
            visit.HasOne<EligibilityCheck>().WithMany().HasForeignKey(v => v.EligibilityCheckId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<VisitLine>(line =>
        {
            line.ToTable("visit_lines", AppSchema);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.ServiceCode).HasMaxLength(30);
            line.Property(l => l.Description).HasMaxLength(200);
            line.Property(l => l.UnitPrice).HasPrecision(19, 2);
            line.Property(l => l.Amount).HasPrecision(19, 2);
            line.HasIndex(l => l.VisitId);
            line.HasOne<Visit>().WithMany().HasForeignKey(l => l.VisitId).OnDelete(DeleteBehavior.Restrict);
        });
        ConfigureOutside(builder);
        ConfigureWaiting(builder);
        ConfigureQuotations(builder);
        ConfigureReceipts(builder);
        builder.Entity<WorkTask>(task =>
        {
            task.ToTable("work_tasks", AppSchema);
            task.Property(t => t.Id).ValueGeneratedNever();
            // Two people never hold the same work, also when they press at the same moment.
            task.HasIndex(t => new { t.ProviderId, t.Kind, t.SubjectId }).IsUnique();
            task.HasIndex(t => t.TakenBy);
            task.HasOne<Organization>().WithMany().HasForeignKey(t => t.ProviderId).OnDelete(DeleteBehavior.Restrict);
            task.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.TakenBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimRevision>(revision =>
        {
            revision.ToTable("claim_revisions", AppSchema);
            revision.Property(r => r.Id).ValueGeneratedNever();
            revision.Property(r => r.Note).HasMaxLength(1000);
            revision.Property(r => r.Total).HasPrecision(19, 2);
            revision.HasIndex(r => new { r.ClaimId, r.Number }).IsUnique();
            revision.HasOne<Claim>().WithMany().HasForeignKey(r => r.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimLine>(line =>
        {
            line.ToTable("claim_lines", AppSchema);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.ServiceCode).HasMaxLength(30);
            line.Property(l => l.Description).HasMaxLength(200);
            line.Property(l => l.UnitPrice).HasPrecision(19, 2);
            line.Property(l => l.Amount).HasPrecision(19, 2);
            line.Property(l => l.Eye).HasDefaultValue(EyeSide.NotStated).HasSentinel(EyeSide.NotStated);
            line.HasIndex(l => l.RevisionId);
            line.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(l => l.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
            line.HasOne<ClaimRevision>().WithMany().HasForeignKey(l => l.RevisionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimDocument>(document =>
        {
            document.ToTable("claim_documents", AppSchema);
            document.Property(d => d.Id).ValueGeneratedNever();
            document.Property(d => d.FileName).HasMaxLength(100);
            document.Property(d => d.ContentType).HasMaxLength(40);
            document.Property(d => d.Sha256).HasMaxLength(32);
            document.HasIndex(d => d.ClaimId);
            document.HasOne<Claim>().WithMany().HasForeignKey(d => d.ClaimId).OnDelete(DeleteBehavior.Restrict);
            document.HasOne<ClaimRevision>().WithMany().HasForeignKey(d => d.RevisionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimDecision>(decision =>
        {
            decision.ToTable("claim_decisions", AppSchema);
            decision.Property(d => d.Id).ValueGeneratedNever();
            decision.Property(d => d.Note).HasMaxLength(1000);
            decision.Property(d => d.RuleVersion).HasMaxLength(20);
            decision.Property(d => d.Submitted).HasPrecision(19, 2);
            decision.Property(d => d.Allowed).HasPrecision(19, 2);
            decision.Property(d => d.MemberPays).HasPrecision(19, 2);
            decision.Property(d => d.InsurerPays).HasPrecision(19, 2);
            decision.HasIndex(d => new { d.ClaimId, d.Round }).IsUnique();
            decision.HasOne<Claim>().WithMany().HasForeignKey(d => d.ClaimId).OnDelete(DeleteBehavior.Restrict);
            decision.HasOne<ClaimRevision>().WithMany().HasForeignKey(d => d.RevisionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimDecisionLine>(line =>
        {
            line.ToTable("claim_decision_lines", AppSchema);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.Allowed).HasPrecision(19, 2);
            line.Property(l => l.MemberPays).HasPrecision(19, 2);
            line.Property(l => l.InsurerPays).HasPrecision(19, 2);
            line.HasIndex(l => new { l.DecisionId, l.LineId }).IsUnique();
            line.HasOne<ClaimDecision>().WithMany().HasForeignKey(l => l.DecisionId).OnDelete(DeleteBehavior.Restrict);
            line.HasOne<ClaimLine>().WithMany().HasForeignKey(l => l.LineId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BenefitReservation>(reservation =>
        {
            reservation.ToTable("benefit_reservations", AppSchema);
            reservation.Property(r => r.Id).ValueGeneratedNever();
            reservation.Property(r => r.Amount).HasPrecision(19, 2);
            reservation.HasIndex(r => new { r.MemberId, r.PlanVersionId });
            reservation.HasIndex(r => r.ClaimId).IsUnique().HasFilter("released_at IS NULL");
            reservation.HasOne<Claim>().WithMany().HasForeignKey(r => r.ClaimId).OnDelete(DeleteBehavior.Restrict);
            reservation.HasOne<ClaimDecision>().WithMany().HasForeignKey(r => r.DecisionId).OnDelete(DeleteBehavior.Restrict);
            reservation.HasOne<PlanVersion>().WithMany().HasForeignKey(r => r.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimEvent>(change =>
        {
            change.ToTable("claim_events", AppSchema);
            change.Property(e => e.Id).ValueGeneratedNever();
            change.Property(e => e.Note).HasMaxLength(1000);
            change.HasIndex(e => new { e.ClaimId, e.At });
            change.HasOne<Claim>().WithMany().HasForeignKey(e => e.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Notice>(notice =>
        {
            notice.ToTable("notices", AppSchema);
            notice.Property(n => n.Id).ValueGeneratedNever();
            notice.HasIndex(n => new { n.OrganizationId, n.CreatedAt });
            notice.HasOne<Claim>().WithMany().HasForeignKey(n => n.ClaimId).OnDelete(DeleteBehavior.Restrict);
            notice.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(n => n.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAuthorizations(ModelBuilder builder)
    {
        builder.Entity<TreatmentAuthorization>(request =>
        {
            request.ToTable("authorizations", AppSchema);
            request.Property(a => a.Id).ValueGeneratedNever();
            request.Ignore(a => a.IsApproved);
            request.Ignore(a => a.IsWaiting);
            request.Property(a => a.Reason).HasMaxLength(1000);
            request.Property(a => a.LateReason).HasMaxLength(1000);
            request.Property(a => a.Code).HasMaxLength(20);
            request.HasIndex(a => a.Code).IsUnique();
            request.HasIndex(a => new { a.ProviderId, a.CreationKey }).IsUnique();
            request.HasIndex(a => new { a.InsurerId, a.State });
            request.HasIndex(a => a.MemberId);
            request.HasOne<Organization>().WithMany().HasForeignKey(a => a.ProviderId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<Organization>().WithMany().HasForeignKey(a => a.InsurerId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<InsuredMember>().WithMany().HasForeignKey(a => a.MemberId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<Enrollment>().WithMany().HasForeignKey(a => a.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<EligibilityCheck>().WithMany().HasForeignKey(a => a.EligibilityCheckId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<Visit>().WithMany().HasForeignKey(a => a.VisitId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationLine>(line =>
        {
            line.ToTable("authorization_lines", AppSchema);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.ServiceCode).HasMaxLength(30);
            line.Property(l => l.Description).HasMaxLength(200);
            line.Property(l => l.UnitPrice).HasPrecision(19, 2);
            line.Property(l => l.Amount).HasPrecision(19, 2);
            line.Property(l => l.Eye).HasDefaultValue(EyeSide.NotStated).HasSentinel(EyeSide.NotStated);
            line.HasIndex(l => new { l.AuthorizationId, l.ServiceCode, l.Eye }).IsUnique();
            line.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(l => l.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationDecision>(decision =>
        {
            decision.ToTable("authorization_decisions", AppSchema);
            decision.Property(d => d.Id).ValueGeneratedNever();
            decision.Property(d => d.Note).HasMaxLength(1000);
            decision.Property(d => d.RuleVersion).HasMaxLength(20);
            decision.Property(d => d.Allowed).HasPrecision(19, 2);
            decision.Property(d => d.InsurerPays).HasPrecision(19, 2);
            decision.HasIndex(d => new { d.AuthorizationId, d.Round }).IsUnique();
            decision.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(d => d.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationDecisionLine>(line =>
        {
            line.ToTable("authorization_decision_lines", AppSchema);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.UnitCap).HasPrecision(19, 2);
            line.Property(l => l.Allowed).HasPrecision(19, 2);
            line.Property(l => l.MemberPays).HasPrecision(19, 2);
            line.Property(l => l.InsurerPays).HasPrecision(19, 2);
            line.HasIndex(l => new { l.DecisionId, l.LineId }).IsUnique();
            line.HasOne<AuthorizationDecision>().WithMany().HasForeignKey(l => l.DecisionId).OnDelete(DeleteBehavior.Restrict);
            line.HasOne<AuthorizationLine>().WithMany().HasForeignKey(l => l.LineId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationConfirmation>(confirmation =>
        {
            confirmation.ToTable("authorization_confirmations", AppSchema);
            confirmation.HasKey(k => k.DecisionId);
            confirmation.Property(k => k.DecisionId).ValueGeneratedNever();
            confirmation.Property(k => k.Note).HasMaxLength(1000);
            confirmation.HasOne<AuthorizationDecision>().WithMany().HasForeignKey(k => k.DecisionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationHold>(hold =>
        {
            hold.ToTable("authorization_holds", AppSchema);
            hold.Property(h => h.Id).ValueGeneratedNever();
            hold.Property(h => h.BenefitCode).HasMaxLength(30);
            hold.Property(h => h.Amount).HasPrecision(19, 2);
            hold.HasIndex(h => h.MemberId);
            hold.HasIndex(h => h.AuthorizationId);
            hold.HasIndex(h => h.DecisionLineId).IsUnique();
            hold.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(h => h.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
            hold.HasOne<AuthorizationDecisionLine>().WithMany().HasForeignKey(h => h.DecisionLineId).OnDelete(DeleteBehavior.Restrict);
            hold.HasOne<PlanVersion>().WithMany().HasForeignKey(h => h.PlanVersionId).OnDelete(DeleteBehavior.Restrict);
            hold.HasOne<PlanBenefit>().WithMany().HasForeignKey(h => h.BenefitId).OnDelete(DeleteBehavior.Restrict);
            hold.HasOne<PlanBenefit>().WithMany().HasForeignKey(h => h.LargerId).OnDelete(DeleteBehavior.Restrict);
            hold.HasOne<Claim>().WithMany().HasForeignKey(h => h.KeptBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationEvent>(change =>
        {
            change.ToTable("authorization_events", AppSchema);
            change.Property(e => e.Id).ValueGeneratedNever();
            change.Property(e => e.Note).HasMaxLength(1000);
            change.HasIndex(e => new { e.AuthorizationId, e.AuthorizationVersion });
            change.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(e => e.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAssistants(ModelBuilder builder)
    {
        builder.Entity<SummaryJob>(job =>
        {
            job.ToTable("summary_jobs", AppSchema);
            job.Property(j => j.Id).ValueGeneratedNever();
            job.Property(j => j.State).HasMaxLength(20);
            job.Property(j => j.CheckpointId).HasMaxLength(100);
            job.Property(j => j.Checkpoint).HasColumnType("jsonb");
            job.HasIndex(j => j.ClaimId).IsUnique().HasFilter("state IN ('Waiting', 'Running')").HasDatabaseName("ux_summary_jobs_open");
            job.HasIndex(j => new { j.ClaimId, j.CreatedAt });
            job.HasOne<Claim>().WithMany().HasForeignKey(j => j.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimSummary>(summary =>
        {
            summary.ToTable("claim_summaries", AppSchema);
            summary.HasKey(s => s.JobId);
            summary.Property(s => s.JobId).ValueGeneratedNever();
            summary.Property(s => s.PromptVersion).HasMaxLength(40);
            summary.Property(s => s.Route).HasMaxLength(20);
            summary.Property(s => s.Model).HasMaxLength(100);
            summary.Property(s => s.Provider).HasMaxLength(100);
            summary.Property(s => s.WhyBuiltIn).HasMaxLength(20);
            summary.Property(s => s.Facts).HasColumnType("jsonb");
            summary.Property(s => s.Sentences).HasColumnType("jsonb");
            summary.Property(s => s.CostUsd).HasPrecision(12, 8);
            summary.HasIndex(s => new { s.ClaimId, s.CreatedAt });
            summary.HasOne<SummaryJob>().WithMany().HasForeignKey(s => s.JobId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ModelCall>(call =>
        {
            call.ToTable("model_calls", AppSchema);
            call.Property(c => c.Id).ValueGeneratedNever();
            call.Property(c => c.Route).HasMaxLength(20);
            call.Property(c => c.Model).HasMaxLength(100);
            call.Property(c => c.Provider).HasMaxLength(100);
            call.Property(c => c.Outcome).HasMaxLength(20);
            call.Property(c => c.ReservedUsd).HasPrecision(12, 8);
            call.Property(c => c.CostUsd).HasPrecision(12, 8);
            call.HasIndex(c => c.At);
        });
    }

    private static void ConfigureIntelligence(ModelBuilder builder)
    {
        builder.Entity<ClaimCheck>(check =>
        {
            check.ToTable("claim_checks", AppSchema);
            check.Property(c => c.Id).ValueGeneratedNever();
            check.HasIndex(c => new { c.ClaimId, c.Revision }).IsUnique();
            check.HasIndex(c => c.NotBefore).HasFilter("state IN ('Waiting', 'Running')");
            check.HasOne<Claim>().WithMany().HasForeignKey(c => c.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ClaimHint>(hint =>
        {
            hint.ToTable("claim_hints", AppSchema);
            hint.Property(h => h.Id).ValueGeneratedNever();
            hint.Property(h => h.Detail).HasMaxLength(200);
            hint.Property(h => h.RuleVersion).HasMaxLength(40);
            hint.HasIndex(h => new { h.ClaimId, h.Revision, h.Kind }).IsUnique();
            hint.HasIndex(h => new { h.InsurerId, h.CreatedAt });
            hint.HasOne<Claim>().WithMany().HasForeignKey(h => h.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<HintReview>(review =>
        {
            review.ToTable("hint_reviews", AppSchema);
            review.HasKey(r => r.HintId);
            review.Property(r => r.HintId).ValueGeneratedNever();
            review.Property(r => r.Note).HasMaxLength(1000);
            review.HasOne<ClaimHint>().WithMany().HasForeignKey(r => r.HintId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<DocumentReading>(reading =>
        {
            reading.ToTable("document_readings", AppSchema);
            reading.HasKey(r => r.DocumentId);
            reading.Property(r => r.DocumentId).ValueGeneratedNever();
            reading.Property(r => r.ReaderVersion).HasMaxLength(40);
            reading.HasIndex(r => r.ClaimId);
            // A clinic may remove a document while it answers a question; its reading goes with it.
            reading.HasOne<ClaimDocument>().WithMany().HasForeignKey(r => r.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ReadingValue>(value =>
        {
            value.ToTable("reading_values", AppSchema);
            value.Property(v => v.Id).ValueGeneratedNever();
            value.Property(v => v.Value).HasMaxLength(200);
            value.Property(v => v.Code).HasMaxLength(30);
            value.Property(v => v.Quote).HasMaxLength(200);
            value.HasIndex(v => new { v.DocumentId, v.Position }).IsUnique();
            value.HasOne<DocumentReading>().WithMany().HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ReadingCorrection>(correction =>
        {
            correction.ToTable("reading_corrections", AppSchema);
            correction.Property(c => c.Id).ValueGeneratedNever();
            correction.Property(c => c.Value).HasMaxLength(200);
            correction.HasIndex(c => new { c.ValueId, c.At });
            correction.HasOne<ReadingValue>().WithMany().HasForeignKey(c => c.ValueId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureSettlements(ModelBuilder builder)
    {
        builder.Entity<DecisionConfirmation>(confirmation =>
        {
            confirmation.ToTable("decision_confirmations", AppSchema);
            confirmation.HasKey(c => c.DecisionId);
            confirmation.Property(c => c.DecisionId).ValueGeneratedNever();
            confirmation.Property(c => c.Note).HasMaxLength(1000);
            confirmation.HasOne<ClaimDecision>().WithMany().HasForeignKey(c => c.DecisionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Settlement>(settlement =>
        {
            settlement.ToTable("settlements", AppSchema);
            settlement.Property(s => s.Id).ValueGeneratedNever();
            settlement.Property(s => s.Amount).HasPrecision(19, 2);
            settlement.Property(s => s.Reason).HasMaxLength(1000);
            settlement.Property(s => s.Reference).HasMaxLength(40);
            settlement.HasIndex(s => s.Reference).IsUnique();
            // One live payment per decision and one live reversal per payment, whatever the program does.
            settlement.HasIndex(s => s.DecisionId).IsUnique().HasDatabaseName("ux_settlements_one_payment")
                .HasFilter("kind = 'Payment' AND state <> 'Cancelled'");
            settlement.HasIndex(s => s.ReversesId).IsUnique().HasDatabaseName("ux_settlements_one_reversal").HasFilter("state <> 'Cancelled'");
            settlement.HasIndex(s => new { s.InsurerId, s.PreparedAt });
            settlement.HasIndex(s => s.ClaimId);
            settlement.HasOne<Claim>().WithMany().HasForeignKey(s => s.ClaimId).OnDelete(DeleteBehavior.Restrict);
            settlement.HasOne<ClaimDecision>().WithMany().HasForeignKey(s => s.DecisionId).OnDelete(DeleteBehavior.Restrict);
            settlement.HasOne<Settlement>().WithMany().HasForeignKey(s => s.ReversesId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<LedgerEntry>(entry =>
        {
            entry.ToTable("ledger_entries", AppSchema);
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.Property(e => e.Amount).HasPrecision(19, 2);
            entry.HasIndex(e => new { e.SettlementId, e.Account }).IsUnique();
            entry.HasIndex(e => new { e.InsurerId, e.At });
            entry.HasOne<Settlement>().WithMany().HasForeignKey(e => e.SettlementId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReconciliationRun>(run =>
        {
            run.ToTable("reconciliation_runs", AppSchema);
            run.Property(r => r.Id).ValueGeneratedNever();
            run.HasIndex(r => new { r.InsurerId, r.At });
        });
        builder.Entity<InsurerSettings>(settings =>
        {
            settings.ToTable("insurer_settings", AppSchema);
            settings.HasKey(s => s.InsurerId);
            settings.Property(s => s.InsurerId).ValueGeneratedNever();
            settings.Property(s => s.SecondApprovalAbove).HasPrecision(19, 2);
            settings.Property(s => s.AuthorizationDays).HasDefaultValue(Domain.Settlements.InsurerSettings.DefaultAuthorizationDays);
            settings.Property(s => s.AnswerHours).HasDefaultValue(AnswerTime.DefaultHours);
            settings.Property(s => s.LateDays).HasDefaultValue(AnswerTime.DefaultLateDays);
            settings.HasOne<Organization>().WithMany().HasForeignKey(s => s.InsurerId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex WordStart();

    private static void ConfigureQuotations(ModelBuilder builder)
    {
        builder.Entity<Quotation>(quotation =>
        {
            quotation.ToTable("quotations", AppSchema);
            quotation.Property(q => q.Id).ValueGeneratedNever();
            // Making one raises the version of the visit, so there is one for each version.
            quotation.HasIndex(q => new { q.VisitId, q.VisitVersion }).IsUnique();
            quotation.HasOne<Visit>().WithMany().HasForeignKey(q => q.VisitId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<QuotationLine>(line =>
        {
            line.ToTable("quotation_lines", AppSchema);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.ServiceCode).HasMaxLength(30);
            line.Property(l => l.Description).HasMaxLength(200);
            foreach (var amount in new[] { nameof(QuotationLine.UnitPrice), nameof(QuotationLine.Amount), nameof(QuotationLine.Allowed), nameof(QuotationLine.InsurerPays), nameof(QuotationLine.InsurerPaysIfAgreed) })
            {
                line.Property(amount).HasPrecision(19, 2);
            }

            line.HasIndex(l => new { l.QuotationId, l.Option, l.Position }).IsUnique();
            line.HasOne<Quotation>().WithMany().HasForeignKey(l => l.QuotationId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureReceipts(ModelBuilder builder)
    {
        builder.Entity<ReceivedPayment>(payment =>
        {
            payment.ToTable("received_payments", AppSchema);
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property(p => p.Amount).HasPrecision(19, 2);
            payment.Property(p => p.Reference).HasMaxLength(60);
            payment.Property(p => p.TakenBackReason).HasMaxLength(300);
            payment.HasIndex(p => new { p.ProviderId, p.CreationKey }).IsUnique();
            payment.HasIndex(p => new { p.ProviderId, p.InsurerId, p.Amount });
            payment.HasOne<Organization>().WithMany().HasForeignKey(p => p.ProviderId).OnDelete(DeleteBehavior.Restrict);
            payment.HasOne<Organization>().WithMany().HasForeignKey(p => p.InsurerId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReceivedPart>(part =>
        {
            part.ToTable("received_parts", AppSchema);
            part.Property(p => p.Id).ValueGeneratedNever();
            part.Property(p => p.Amount).HasPrecision(19, 2);
            part.HasIndex(p => new { p.PaymentId, p.ClaimId }).IsUnique();
            part.HasIndex(p => p.ClaimId);
            part.HasOne<ReceivedPayment>().WithMany().HasForeignKey(p => p.PaymentId).OnDelete(DeleteBehavior.Restrict);
            part.HasOne<Claim>().WithMany().HasForeignKey(p => p.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureWaiting(ModelBuilder builder)
    {
        builder.Entity<TreatmentNote>(note =>
        {
            note.ToTable("treatment_notes", AppSchema);
            note.Property(n => n.Id).ValueGeneratedNever();
            note.HasIndex(n => n.AuthorizationId).IsUnique().HasFilter("revoked_at IS NULL");
            note.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(n => n.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationFile>(file =>
        {
            file.ToTable("authorization_files", AppSchema);
            file.Property(f => f.Id).ValueGeneratedNever();
            file.Property(f => f.FileName).HasMaxLength(100);
            file.Property(f => f.ContentType).HasMaxLength(40);
            file.Property(f => f.Sha256).HasMaxLength(32);
            file.HasIndex(f => f.AuthorizationId);
            file.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(f => f.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthorizationWithdrawal>(withdrawal =>
        {
            withdrawal.ToTable("authorization_withdrawals", AppSchema);
            withdrawal.Property(w => w.Id).ValueGeneratedNever();
            withdrawal.Property(w => w.Reason).HasMaxLength(1000);
            withdrawal.Ignore(w => w.IsOpen);
            withdrawal.HasIndex(w => w.AuthorizationId).IsUnique().HasFilter("needs_second_person AND agreed IS NULL");
            withdrawal.HasOne<TreatmentAuthorization>().WithMany().HasForeignKey(w => w.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    /// <summary>These tables point only at organizations and at each other. Nothing points from them to a claim, a decision or a payment, or back (ADR-039).</summary>
    private static void ConfigureOutside(ModelBuilder builder)
    {
        builder.Entity<OutsideInsurer>(insurer =>
        {
            insurer.ToTable("outside_insurers", AppSchema);
            insurer.Property(i => i.Id).ValueGeneratedNever();
            insurer.Property(i => i.Name).HasMaxLength(100);
            insurer.HasIndex(i => i.ProviderId);
            insurer.HasOne<Organization>().WithMany().HasForeignKey(i => i.ProviderId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutsideRecord>(record =>
        {
            record.ToTable("outside_records", AppSchema);
            record.Property(r => r.Id).ValueGeneratedNever();
            record.Property(r => r.PatientNumber).HasMaxLength(30);
            record.Property(r => r.Initials).HasMaxLength(4);
            record.Property(r => r.AnsweredBy).HasMaxLength(100);
            record.Property(r => r.Reference).HasMaxLength(40);
            record.Property(r => r.Amount).HasPrecision(19, 2);
            record.Property(r => r.SpokeTo).HasMaxLength(100);
            record.Property(r => r.Reason).HasMaxLength(500);
            record.Ignore(r => r.CanTakeFiles);
            record.HasIndex(r => new { r.ProviderId, r.CreationKey }).IsUnique();
            record.HasIndex(r => new { r.ProviderId, r.RecordedAt });
            record.HasOne<Organization>().WithMany().HasForeignKey(r => r.ProviderId).OnDelete(DeleteBehavior.Restrict);
            record.HasOne<OutsideInsurer>().WithMany().HasForeignKey(r => r.InsurerId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutsideService>(service =>
        {
            service.ToTable("outside_services", AppSchema);
            service.Property(s => s.Id).ValueGeneratedNever();
            service.Property(s => s.Description).HasMaxLength(200);
            service.HasIndex(s => new { s.RecordId, s.Position }).IsUnique();
            service.HasOne<OutsideRecord>().WithMany().HasForeignKey(s => s.RecordId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutsideFile>(file =>
        {
            file.ToTable("outside_files", AppSchema);
            file.Property(f => f.Id).ValueGeneratedNever();
            file.Property(f => f.FileName).HasMaxLength(100);
            file.Property(f => f.ContentType).HasMaxLength(40);
            file.Property(f => f.Sha256).HasMaxLength(32);
            file.HasIndex(f => f.RecordId);
            file.HasOne<OutsideRecord>().WithMany().HasForeignKey(f => f.RecordId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutsideEvent>(entry =>
        {
            entry.ToTable("outside_events", AppSchema);
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.Property(e => e.SpokeTo).HasMaxLength(100);
            entry.Property(e => e.Reason).HasMaxLength(500);
            entry.HasIndex(e => new { e.RecordId, e.RecordVersion }).IsUnique();
            entry.HasOne<OutsideRecord>().WithMany().HasForeignKey(e => e.RecordId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutsideBill>(bill =>
        {
            bill.ToTable("outside_bills", AppSchema);
            bill.Property(b => b.Id).ValueGeneratedNever();
            bill.Property(b => b.Amount).HasPrecision(19, 2);
            bill.Property(b => b.TakenBackReason).HasMaxLength(300);
            bill.HasIndex(b => new { b.ProviderId, b.CreationKey }).IsUnique();
            bill.HasIndex(b => b.RecordId).IsUnique().HasFilter("taken_back_at IS NULL"); // one bill for each record
            bill.HasOne<Organization>().WithMany().HasForeignKey(b => b.ProviderId).OnDelete(DeleteBehavior.Restrict);
            bill.HasOne<OutsideRecord>().WithMany().HasForeignKey(b => b.RecordId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutsidePayment>(payment =>
        {
            payment.ToTable("outside_payments", AppSchema);
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property(p => p.Amount).HasPrecision(19, 2);
            payment.Property(p => p.Reference).HasMaxLength(60);
            payment.Property(p => p.TakenBackReason).HasMaxLength(300);
            payment.HasIndex(p => new { p.ProviderId, p.CreationKey }).IsUnique();
            payment.HasIndex(p => new { p.ProviderId, p.InsurerId, p.Amount });
            payment.HasOne<Organization>().WithMany().HasForeignKey(p => p.ProviderId).OnDelete(DeleteBehavior.Restrict);
            payment.HasOne<OutsideInsurer>().WithMany().HasForeignKey(p => p.InsurerId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutsidePaymentPart>(part =>
        {
            part.ToTable("outside_payment_parts", AppSchema);
            part.Property(p => p.Id).ValueGeneratedNever();
            part.Property(p => p.Amount).HasPrecision(19, 2);
            part.HasIndex(p => new { p.PaymentId, p.BillId }).IsUnique();
            part.HasIndex(p => p.BillId);
            part.HasOne<OutsidePayment>().WithMany().HasForeignKey(p => p.PaymentId).OnDelete(DeleteBehavior.Restrict);
            part.HasOne<OutsideBill>().WithMany().HasForeignKey(p => p.BillId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
