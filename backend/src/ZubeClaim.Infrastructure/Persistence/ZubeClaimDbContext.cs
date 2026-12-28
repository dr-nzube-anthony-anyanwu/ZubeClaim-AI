using Microsoft.EntityFrameworkCore;

namespace ZubeClaim.Infrastructure.Persistence;

// No business tables or automatic migrations in Phase 01.
public sealed class ZubeClaimDbContext(DbContextOptions<ZubeClaimDbContext> options)
    : DbContext(options) { }
