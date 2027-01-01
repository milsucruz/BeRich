using BeRich.Domain.Common;
using BeRich.Domain.Spending;
using BeRich.Infrastructure.Common.Identity;

using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BeRich.Infrastructure.Common.Persistence;

/// <summary>
/// The single DbContext of BeRich. Each area keeps its tables in its own schema.
/// It holds the Identity user tables, without roles: there is a single user.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityUserContext<AppUser, Guid>(options)
{
    public const string AppSchema = "app";

    public const string SpendingSchema = "spending";

    /// <summary>Kept in the app schema, so berich_app never sees it (no grant is given).</summary>
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public static void ConfigureNpgsql(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, AppSchema));
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        IdentityConfiguration.Apply(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
