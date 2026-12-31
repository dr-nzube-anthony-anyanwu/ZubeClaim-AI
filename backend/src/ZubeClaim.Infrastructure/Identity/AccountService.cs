using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Identity;

public enum SignInOutcome
{
    /// <summary>One answer for a wrong password, unknown email or locked account, so callers learn nothing.</summary>
    Refused,
    CodeNeeded,
    SignedIn,
}

public enum AcceptOutcome
{
    NotValid,
    SignInFirst,
    PasswordRefused,
    Accepted,
}

public sealed record SignInResult(SignInOutcome Outcome, UserSession? Session = null);
public sealed record AcceptResult(AcceptOutcome Outcome, UserSession? Session = null, IReadOnlyList<string>? Problems = null);
public sealed record AccountView(string DisplayName, string Email, bool TwoStepsEnabled);

/// <summary>Sign-in, two-step sign-in, sessions and joining by invitation.</summary>
public sealed class AccountService(
    UserManager<ApplicationUser> users, ZubeClaimDbContext database, ActorTransaction transactions, AuditTrail audit,
    IOrganizationService organizations, TimeProvider clock)
{
    private static readonly TimeSpan CodeReuseWindow = TimeSpan.FromMinutes(5);
    private static string? s_decoyHash;

    public async Task<SignInResult> SignInAsync(
        string email, string password, string? code, string? recoveryCode, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            // Do the same slow work as for a real account, so timing does not reveal which emails exist.
            s_decoyHash ??= users.PasswordHasher.HashPassword(new ApplicationUser(), Guid.NewGuid().ToString());
            users.PasswordHasher.VerifyHashedPassword(new ApplicationUser(), s_decoyHash, password);
            return await RefuseAsync(null, cancellationToken);
        }

        var passwordIsRight = await users.CheckPasswordAsync(user, password);
        if (await users.IsLockedOutAsync(user))
        {
            return await RefuseAsync(user.Id, cancellationToken);
        }

        if (!passwordIsRight)
        {
            await users.AccessFailedAsync(user);
            return await RefuseAsync(user.Id, cancellationToken);
        }

        if (user.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(recoveryCode))
            {
                return new SignInResult(SignInOutcome.CodeNeeded);
            }

            var accepted = string.IsNullOrWhiteSpace(code)
                ? (await users.RedeemTwoFactorRecoveryCodeAsync(user, recoveryCode!.Trim())).Succeeded
                : await UseCodeAsync(user, code);
            if (!accepted)
            {
                await users.AccessFailedAsync(user);
                return await RefuseAsync(user.Id, cancellationToken);
            }
        }

        await users.ResetAccessFailedCountAsync(user);
        return new SignInResult(SignInOutcome.SignedIn,
            await StartSessionAsync(user.Id, user.TwoFactorEnabled, "account.signed_in", cancellationToken));
    }

    /// <summary>Runs on every request: a session ended or a role changed a moment ago takes effect now.</summary>
    public async Task<Actor?> FindActorAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var session = await database.Sessions.SingleOrDefaultAsync(
            s => s.Id == sessionId && s.UserId == userId, cancellationToken);
        if (session is null || !session.IsValid(now))
        {
            return null;
        }

        if (now - session.LastSeenAt > TimeSpan.FromMinutes(1))
        {
            session.Seen(now);
            await database.SaveChangesAsync(cancellationToken);
        }

        var membership = session.ActiveOrganizationId is { } organizationId
            ? (await organizations.ListOwnMembershipsAsync(userId, cancellationToken))
                .FirstOrDefault(m => m.OrganizationId == organizationId)
            : null;
        return new Actor(userId, sessionId, session.UsedTwoSteps, membership is null
            ? null
            : new ActiveOrganization(membership.OrganizationId, membership.Type, membership.Role, membership.Duties));
    }

    public async Task<bool> SwitchOrganizationAsync(Actor actor, Guid organizationId, CancellationToken cancellationToken)
    {
        var own = await organizations.ListOwnMembershipsAsync(actor.UserId, cancellationToken);
        if (own.All(m => m.OrganizationId != organizationId))
        {
            return false;
        }

        var session = await database.Sessions.SingleAsync(s => s.Id == actor.SessionId, cancellationToken);
        session.ActiveOrganizationId = organizationId;
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SignOutAsync(Actor actor, bool everywhere, CancellationToken cancellationToken)
    {
        await EndSessionsAsync(actor.UserId, everywhere ? null : actor.SessionId, cancellationToken);
        await RecordAsync(everywhere ? "account.signed_out_everywhere" : "account.signed_out", actor.UserId, true, cancellationToken);
    }

    public async Task<AccountView> DescribeAsync(Actor actor)
    {
        var user = await RequireUserAsync(actor.UserId);
        return new AccountView(user.DisplayName, user.Email!, user.TwoFactorEnabled);
    }

    /// <summary>Returns the secret for the authenticator app, or null if refused. The password is asked again.</summary>
    public async Task<string?> BeginTwoStepsAsync(Actor actor, string password, CancellationToken cancellationToken)
    {
        var user = await RequireUserAsync(actor.UserId);
        if (user.TwoFactorEnabled || !await ConfirmPasswordAsync(user, password, cancellationToken))
        {
            return null;
        }

        await users.ResetAuthenticatorKeyAsync(user);
        return await users.GetAuthenticatorKeyAsync(user);
    }

    /// <summary>Turns two-step sign-in on. Every old session ends and a new, stronger one starts.</summary>
    public async Task<(UserSession Session, IReadOnlyList<string> RecoveryCodes)?> FinishTwoStepsAsync(
        Actor actor, string code, CancellationToken cancellationToken)
    {
        var user = await RequireUserAsync(actor.UserId);
        if (user.TwoFactorEnabled || await users.IsLockedOutAsync(user) || !await UseCodeAsync(user, code))
        {
            if (!user.TwoFactorEnabled)
            {
                await users.AccessFailedAsync(user);
            }

            return null;
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        await EndSessionsAsync(user.Id, null, cancellationToken);
        var session = await StartSessionAsync(user.Id, true, "account.two_steps_enabled", cancellationToken);
        return (session, recoveryCodes!.ToList());
    }

    /// <summary>Null means the current password was wrong. Otherwise a list of problems, empty when it worked.</summary>
    public async Task<(UserSession? Session, IReadOnlyList<string> Problems)?> ChangePasswordAsync(
        Actor actor, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await RequireUserAsync(actor.UserId);
        if (!await ConfirmPasswordAsync(user, currentPassword, cancellationToken))
        {
            return null;
        }

        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            return (null, Problems(result));
        }

        await EndSessionsAsync(user.Id, null, cancellationToken);
        return (await StartSessionAsync(user.Id, actor.UsedTwoSteps, "account.password_changed", cancellationToken), []);
    }

    public async Task<AcceptResult> AcceptInvitationAsync(
        string token, string? displayName, string? password, Guid? signedInUserId, CancellationToken cancellationToken)
    {
        var hash = InvitationTokens.Hash(token);
        var now = clock.GetUtcNow();
        var offer = await transactions.RunAsync(null, null, context => context.Invitations.AsNoTracking()
            .SingleOrDefaultAsync(i => i.TokenHash == hash, cancellationToken), cancellationToken, hash);
        var memberOffer = offer is not null ? null : await transactions.RunAsync(null, null, context => context.MemberInvitations.AsNoTracking()
            .SingleOrDefaultAsync(i => i.TokenHash == hash, cancellationToken), cancellationToken, hash);
        var email = offer?.CanBeAccepted(now) is true ? offer.Email : memberOffer?.CanBeAccepted(now) is true ? memberOffer.Email : null;
        if (email is null)
        {
            return new AcceptResult(AcceptOutcome.NotValid);
        }

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            // Opening the link proves access to the address, so it counts as confirmed.
            user = new ApplicationUser
            {
                Id = Guid.CreateVersion7(now),
                UserName = email.ToLowerInvariant(),
                Email = email.ToLowerInvariant(),
                EmailConfirmed = true,
                DisplayName = displayName!.Trim(),
            };
            var created = await users.CreateAsync(user, password!);
            if (!created.Succeeded)
            {
                return new AcceptResult(AcceptOutcome.PasswordRefused, Problems: Problems(created));
            }
        }
        else if (signedInUserId != user.Id)
        {
            return new AcceptResult(AcceptOutcome.SignInFirst);
        }

        var joined = memberOffer is not null ? await JoinAsMemberAsync(user.Id, hash, cancellationToken) : await transactions.RunAsync(user.Id, null, async context =>
        {
            // Lock the invitation so two simultaneous attempts cannot both use it.
            var invitation = await context.Invitations
                .FromSql($"SELECT * FROM app.invitations WHERE token_hash = {hash} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken);
            var organization = invitation is null ? null : await context.Organizations.AsNoTracking()
                .SingleOrDefaultAsync(o => o.Id == invitation.OrganizationId, cancellationToken);
            if (invitation is null || organization is null || !invitation.CanBeAccepted(now) ||
                await context.StaffMemberships.AnyAsync(
                    m => m.UserId == user.Id && m.OrganizationId == organization.Id, cancellationToken))
            {
                return false;
            }

            context.StaffMemberships.Add(
                StaffMembership.Create(user.Id, organization.Id, organization.Type, invitation.Role, now, invitation.Duties));
            await context.SaveChangesAsync(cancellationToken);
            invitation.Accept(now);
            await context.SaveChangesAsync(cancellationToken);

            await transactions.EnterOrganizationAsync(user.Id, organization.Id, cancellationToken);
            audit.Add("invitation.accepted", user.Id, organization.Id, invitation.Id);
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken, hash);
        if (!joined)
        {
            return new AcceptResult(AcceptOutcome.NotValid);
        }

        return new AcceptResult(AcceptOutcome.Accepted, signedInUserId is null
            ? await StartSessionAsync(user.Id, false, "account.signed_in", cancellationToken)
            : null);
    }

    /// <summary>
    /// Finishes a reset: new password, two-step sign-in off until it is set up again, every session ended.
    /// Null means the link is not valid; otherwise a list of password problems, empty when it worked.
    /// </summary>
    public async Task<IReadOnlyList<string>?> FinishResetAsync(string token, string newPassword, CancellationToken cancellationToken)
    {
        var hash = InvitationTokens.Hash(token);
        if (await FindResetAsync(hash, cancellationToken) is not { } target)
        {
            return null;
        }

        var user = await RequireUserAsync(target.UserId);
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, user, newPassword);
            if (!result.Succeeded)
            {
                return Problems(result);
            }
        }

        // Use up the link first. If anything later fails, a new link is needed, which is the safe direction.
        DateTimeOffset? now = clock.GetUtcNow();
        var used = await transactions.RunAsync(null, null, async context =>
        {
            var changed = await context.SignInResets.Where(r => r.TokenHash == hash && r.UsedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(r => r.UsedAt, now), cancellationToken);
            audit.Add("account.sign_in_reset", null, null, target.UserId);
            await context.SaveChangesAsync(cancellationToken);
            return changed == 1;
        }, cancellationToken, hash);
        if (!used)
        {
            return null;
        }

        await EndSessionsAsync(user.Id, null, cancellationToken);
        Require(await users.RemovePasswordAsync(user));
        Require(await users.AddPasswordAsync(user, newPassword));
        Require(await users.SetTwoFactorEnabledAsync(user, false));
        Require(await users.ResetAuthenticatorKeyAsync(user));
        Require(await users.SetLockoutEndDateAsync(user, null));
        Require(await users.ResetAccessFailedCountAsync(user));
        await EndSessionsAsync(user.Id, null, cancellationToken);
        return [];
    }

    // The database checks the link, the email and the insurance record, and connects them in one step.
    private Task<bool> JoinAsMemberAsync(Guid userId, byte[] hash, CancellationToken cancellationToken) =>
        transactions.RunAsync(userId, null, context => context.Database
            .SqlQuery<bool>($"SELECT app.join_as_member() AS \"Value\"").SingleAsync(cancellationToken), cancellationToken, hash);

    // The database confirms the link and, again at this moment, that the reset is still allowed.
    private Task<ResetTarget?> FindResetAsync(byte[] hash, CancellationToken cancellationToken) =>
        transactions.RunAsync(null, null, context => context.Database
            .SqlQuery<ResetTarget>($"SELECT id AS \"Id\", user_id AS \"UserId\" FROM app.reset_target()")
            .SingleOrDefaultAsync(cancellationToken), cancellationToken, hash);

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("The account could not be updated.");
        }
    }

    private sealed record ResetTarget(Guid Id, Guid UserId);

    private async Task<bool> UseCodeAsync(ApplicationUser user, string code)
    {
        var digits = code.Replace(" ", string.Empty, StringComparison.Ordinal);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{user.Id}:{digits}"));
        var now = clock.GetUtcNow();
        if (user.LastCodeHash is { } last && now - user.LastCodeAt < CodeReuseWindow &&
            CryptographicOperations.FixedTimeEquals(last, hash))
        {
            return false;
        }

        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, digits))
        {
            return false;
        }

        // If the same code arrives twice at once, only one update succeeds.
        user.LastCodeHash = hash;
        user.LastCodeAt = now;
        return (await users.UpdateAsync(user)).Succeeded;
    }

    private async Task<bool> ConfirmPasswordAsync(ApplicationUser user, string password, CancellationToken cancellationToken)
    {
        if (!await users.IsLockedOutAsync(user) && await users.CheckPasswordAsync(user, password))
        {
            return true;
        }

        await users.AccessFailedAsync(user);
        await RecordAsync("account.password_check_failed", user.Id, false, cancellationToken);
        return false;
    }

    private async Task<UserSession> StartSessionAsync(
        Guid userId, bool usedTwoSteps, string action, CancellationToken cancellationToken)
    {
        var own = await organizations.ListOwnMembershipsAsync(userId, cancellationToken);
        var session = UserSession.Start(userId, usedTwoSteps, own.Count > 0 ? own[0].OrganizationId : null, clock.GetUtcNow());
        return await transactions.RunAsync(userId, null, async context =>
        {
            context.Sessions.Add(session);
            audit.Add(action, userId, null, null);
            await context.SaveChangesAsync(cancellationToken);
            return session;
        }, cancellationToken);
    }

    private Task<int> EndSessionsAsync(Guid userId, Guid? onlySession, CancellationToken cancellationToken)
    {
        DateTimeOffset? now = clock.GetUtcNow();
        return database.Sessions
            .Where(s => s.UserId == userId && s.EndedAt == null && (onlySession == null || s.Id == onlySession))
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.EndedAt, now), cancellationToken);
    }

    private async Task<SignInResult> RefuseAsync(Guid? userId, CancellationToken cancellationToken)
    {
        // The attempt is recorded without an actor, because nobody has proved who they are.
        await RecordAsync("account.sign_in_refused", null, false, cancellationToken, userId);
        return new SignInResult(SignInOutcome.Refused);
    }

    private Task<int> RecordAsync(
        string action, Guid? actorId, bool succeeded, CancellationToken cancellationToken, Guid? subjectId = null) =>
        transactions.RunAsync(actorId, null, context =>
        {
            audit.Add(action, actorId, null, subjectId, succeeded);
            return context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    private async Task<ApplicationUser> RequireUserAsync(Guid userId) =>
        await users.FindByIdAsync(userId.ToString()) ?? throw new InvalidOperationException("The account is missing.");

    private static List<string> Problems(IdentityResult result) =>
        result.Errors.Select(error => error.Description).ToList();
}
