using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Audit;
using ZubeClaim.Domain.Organizations;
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
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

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
            membership.HasIndex(m => new { m.UserId, m.OrganizationId }).IsUnique();
            membership.HasIndex(m => m.OrganizationId);
            membership.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
            membership.HasOne<Organization>().WithMany().HasForeignKey(m => m.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Invitation>(invitation =>
        {
            invitation.ToTable("invitations", AppSchema);
            invitation.Property(i => i.Id).ValueGeneratedNever();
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
            member.HasOne<Organization>().WithMany().HasForeignKey(m => m.InsurerId).OnDelete(DeleteBehavior.Restrict);
            member.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuditEvent>(audit =>
        {
            audit.ToTable("audit_events", AppSchema);
            audit.Property(a => a.Id).ValueGeneratedNever();
            audit.Property(a => a.Action).HasMaxLength(60);
            audit.Property(a => a.RequestId).HasMaxLength(64);
            audit.HasIndex(a => new { a.OrganizationId, a.At });
        });

        foreach (var property in builder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            property.SetColumnName(WordStart().Replace(property.Name, "_$1").ToLowerInvariant());
        }
    }

    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex WordStart();
}
