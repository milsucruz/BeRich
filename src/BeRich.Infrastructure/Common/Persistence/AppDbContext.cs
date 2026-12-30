using BeRich.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace BeRich.Infrastructure.Common.Persistence;

/// <summary>The single DbContext of BeRich. Each area keeps its tables in its own schema.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string AppSchema = "app";

    /// <summary>Kept in the app schema, so berich_app never sees it (no grant is given).</summary>
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    public static void ConfigureNpgsql(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, AppSchema));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
