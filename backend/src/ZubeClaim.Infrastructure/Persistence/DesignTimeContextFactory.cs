using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ZubeClaim.Infrastructure.Persistence;

/// <summary>Used only by the tool that writes migration files. It never connects to a database.</summary>
public sealed class DesignTimeContextFactory : IDesignTimeDbContextFactory<ZubeClaimDbContext>
{
    public ZubeClaimDbContext CreateDbContext(string[] args) =>
        new(MigrationOptions.Create("Host=127.0.0.1;Port=1;Database=design-time-only"));
}

public static class MigrationOptions
{
    public static DbContextOptions<ZubeClaimDbContext> Create(string connectionString) =>
        new DbContextOptionsBuilder<ZubeClaimDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("migrations", ZubeClaimDbContext.AppSchema))
            .Options;
}
