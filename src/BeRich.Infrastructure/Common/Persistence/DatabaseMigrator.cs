using Microsoft.EntityFrameworkCore;

namespace BeRich.Infrastructure.Common.Persistence;

/// <summary>Applies the EF Core migrations as berich_migrator. Never called on API startup (B6).</summary>
public static class DatabaseMigrator
{
    /// <returns>The migrations that were applied; empty when the database was already up to date.</returns>
    public static async Task<IReadOnlyList<string>> MigrateAsync(
        string migratorConnectionString,
        CancellationToken cancellationToken = default)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.ConfigureNpgsql(options, migratorConnectionString);

        await using var context = new AppDbContext(options.Options);
        string[] pending = [.. await context.Database.GetPendingMigrationsAsync(cancellationToken)];
        await context.Database.MigrateAsync(cancellationToken);
        return pending;
    }
}
