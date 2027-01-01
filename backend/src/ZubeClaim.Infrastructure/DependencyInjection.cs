using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using ZubeClaim.Application.Abstractions;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Application.Authorizations;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Intelligence;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Portals;
using ZubeClaim.Application.Receipts;
using ZubeClaim.Application.Settlements;
using ZubeClaim.Application.Outside;
using ZubeClaim.Application.Visits;
using ZubeClaim.Application.Work;
using ZubeClaim.Infrastructure.Assistants;
using ZubeClaim.Infrastructure.Authorizations;
using ZubeClaim.Infrastructure.Claims;
using ZubeClaim.Infrastructure.Coverage;
using ZubeClaim.Infrastructure.Identity;
using ZubeClaim.Infrastructure.Intelligence;
using ZubeClaim.Infrastructure.Organizations;
using ZubeClaim.Infrastructure.Persistence;
using ZubeClaim.Infrastructure.Portals;
using ZubeClaim.Infrastructure.Receipts;
using ZubeClaim.Infrastructure.Settlements;
using ZubeClaim.Infrastructure.Outside;
using ZubeClaim.Infrastructure.Visits;
using ZubeClaim.Infrastructure.Work;

namespace ZubeClaim.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        AddDatabase(services);
        AddAccounts(services, configuration);

        services.AddOptions<InvitationOptions>().BindConfiguration("Invitations");
        services.AddSingleton<IInvitationDelivery, FileInvitationDelivery>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<IOrganizationService>(provider => provider.GetRequiredService<OrganizationService>());
        services.AddScoped<IAccessRequestService, AccessRequestService>();
        services.AddScoped<IGuardianService, GuardianService>();
        services.AddSingleton<AccessRequestCleaner>();
        services.AddHostedService(provider => provider.GetRequiredService<AccessRequestCleaner>());
        services.AddScoped<ICoverageService, CoverageService>();
        services.AddOptions<OverviewOptions>().BindConfiguration("BenefitOverview")
            .Validate(options => options.MostPerHour > 0, "Setting 'BenefitOverview:MostPerHour' must be positive.").ValidateOnStart();
        services.AddScoped<IEligibilityService, EligibilityService>();
        services.AddOptions<ScannerOptions>().BindConfiguration("Scanner")
            .Validate(options => options is { Port: > 0, TimeoutSeconds: > 0, OldestListDays: > 0 }, "Setting 'Scanner:Port' is required.")
            .ValidateOnStart();
        services.AddSingleton<IVirusScanner, ClamAvScanner>();
        services.AddSingleton<IValidateOptions<DocumentStoreOptions>, DocumentStoreValidator>();
        services.AddOptions<DocumentStoreOptions>().BindConfiguration("Documents").ValidateOnStart();
        services.AddSingleton<IDocumentStore, EncryptedDocumentStore>();
        services.AddSingleton<ProtectedFiles>();
        services.AddScoped<IOutsideService, OutsideRecordService>();
        services.AddScoped<IClaimService, ClaimService>();
        services.AddScoped<IAuthorizationService, AuthorizationService>();
        services.AddScoped<IWaitingService, WaitingService>();
        services.AddScoped<IVisitService, VisitService>();
        services.AddScoped<IQuotationService, QuotationService>();
        services.AddScoped<IReadinessService, ReadinessService>();
        services.AddScoped<IWorkService, WorkService>();
        services.AddSingleton<HoldCleaner>();
        services.AddHostedService(provider => provider.GetRequiredService<HoldCleaner>());
        services.AddScoped<ISettlementService, SettlementService>();
        services.AddScoped<IClinicMoneyService, ClinicMoneyService>();
        services.AddScoped<IOutsideMoneyService, OutsideMoneyService>();
        services.AddScoped<IMemberPortal, MemberPortal>();
        services.AddScoped<IInsightService, InsightService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<IHintService, HintService>();
        services.AddSingleton<IValidateOptions<IntelligenceOptions>, IntelligenceOptionsValidator>();
        services.AddOptions<IntelligenceOptions>().BindConfiguration("Intelligence").ValidateOnStart();
        services.AddHttpClient<IDocumentReader, HttpDocumentReader>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(130); // the service itself stops after 120
            http.MaxResponseContentBufferSize = 1024 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false });
        services.AddSingleton(_ => new WorkerDatabase(configuration.GetConnectionString(WorkerDatabase.ConnectionStringName) is { Length: > 0 } connection
            ? WorkerSource(connection)
            : null));
        services.AddSingleton<ClaimChecker>();
        services.AddHostedService<ClaimCheckWorker>();
        services.AddSingleton<IValidateOptions<AssistantOptions>, AssistantOptionsValidator>();
        services.AddOptions<AssistantOptions>().BindConfiguration("Assistants").ValidateOnStart();
        services.AddHttpClient<IModelGateway, OpenRouterGateway>(http => http.MaxResponseContentBufferSize = 256 * 1024)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) });
        services.AddSingleton<SummaryRunner>();
        services.AddHostedService<SummaryWorker>();
        services.AddScoped<ISummaryService, SummaryService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<IPaymentService, SimulatedPaymentService>(); // pretend money only (ADR-006)
        return services;
    }

    private static NpgsqlDataSource WorkerSource(string connection)
    {
        var builder = new NpgsqlDataSourceBuilder(connection);
        builder.ConnectionStringBuilder.Timeout = 3;
        builder.ConnectionStringBuilder.CommandTimeout = 10;
        builder.ConnectionStringBuilder.MaxPoolSize = 3;
        builder.ConnectionStringBuilder.IncludeErrorDetail = false;
        builder.ConnectionStringBuilder.LogParameters = false;
        builder.ConnectionStringBuilder.PersistSecurityInfo = false;
        return builder.Build();
    }

    private static void AddDatabase(IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>();
        services.AddOptions<DatabaseOptions>()
            .Configure<IConfiguration>((options, settings) =>
                options.ConnectionString = settings.GetConnectionString(DatabaseOptions.ConnectionStringName))
            .ValidateOnStart();

        // One shared source owns the connection pool. It connects only when first used,
        // so the API can start while the database is down.
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            var builder = new NpgsqlDataSourceBuilder(options.ConnectionString);
            builder.ConnectionStringBuilder.Timeout = 3;
            builder.ConnectionStringBuilder.CommandTimeout = 10; // long enough to wait behind others on the same claim
            builder.ConnectionStringBuilder.IncludeErrorDetail = false;
            builder.ConnectionStringBuilder.LogParameters = false;
            builder.ConnectionStringBuilder.PersistSecurityInfo = false;
            return builder.Build();
        });

        services.AddSingleton<IDatabaseProbe, PostgresProbe>();
        services.AddDbContext<ZubeClaimDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));
        services.AddScoped<ActorTransaction>();
        services.AddScoped<AuditTrail>();
    }

    private static void AddAccounts(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddSingleton<IValidateOptions<KeyProtectionOptions>, KeyProtectionValidator>();
        services.AddOptions<KeyProtectionOptions>().BindConfiguration(KeyProtectionOptions.Section).ValidateOnStart();

        var protection = services.AddDataProtection()
            .SetApplicationName("ZubeClaim-AI")
            .PersistKeysToDbContext<ZubeClaimDbContext>();
        if (KeyProtectionOptions.TryLoad(configuration) is { } certificate)
        {
            protection.ProtectKeysWithCertificate(certificate);
        }

        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // Length matters most. Forced symbols lead people to predictable passwords.
                options.Password.RequiredLength = 14;
                options.Password.RequiredUniqueChars = 6;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddUserStore<EncryptedUserStore>()
            .AddTokenProvider<AuthenticatorTokenProvider<ApplicationUser>>(TokenOptions.DefaultAuthenticatorProvider);
        services.AddScoped<AccountService>();
    }
}
