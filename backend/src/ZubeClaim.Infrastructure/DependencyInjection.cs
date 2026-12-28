using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using ZubeClaim.Application.Abstractions;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>();
        services.AddOptions<DatabaseOptions>()
            .Configure<IConfiguration>((options, configuration) =>
                options.ConnectionString = configuration.GetConnectionString(DatabaseOptions.ConnectionStringName))
            .ValidateOnStart();

        // One shared source owns the connection pool. It connects only when first used,
        // so the API can start while the database is down.
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            var builder = new NpgsqlDataSourceBuilder(options.ConnectionString);
            builder.ConnectionStringBuilder.Timeout = 3;
            builder.ConnectionStringBuilder.CommandTimeout = 3;
            builder.ConnectionStringBuilder.IncludeErrorDetail = false;
            builder.ConnectionStringBuilder.LogParameters = false;
            builder.ConnectionStringBuilder.PersistSecurityInfo = false;
            return builder.Build();
        });

        services.AddSingleton<IDatabaseProbe, PostgresProbe>();
        services.AddDbContext<ZubeClaimDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));

        return services;
    }
}
