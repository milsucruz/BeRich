using System.Text.RegularExpressions;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;

using Npgsql;

using Testcontainers.PostgreSql;

namespace BeRich.IntegrationTests.Database;

/// <summary>
/// A throwaway PostgreSQL with the same image and init script as compose.yaml, so the tests
/// exercise the real database users (B5) instead of a superuser.
/// </summary>
public partial class PostgresDatabase : IAsyncLifetime
{
    private const string _migratorPassword = "migrator-test-password";
    private const string _appPassword = "app-test-password";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(ComposeImage())
        .WithDatabase("berich")
        .WithUsername("postgres")
        .WithPassword("superuser-test-password")
        .WithEnvironment("BERICH_MIGRATOR_PASSWORD", _migratorPassword)
        .WithEnvironment("BERICH_APP_PASSWORD", _appPassword)
        .WithResourceMapping(
            FilePath.Of(Path.Combine(AppContext.BaseDirectory, "postgres-init", "01-create-roles.sh")),
            DirectoryPath.Of("/docker-entrypoint-initdb.d/"),
            fileMode: UnixFileModes.UserRead | UnixFileModes.UserExecute | UnixFileModes.GroupRead | UnixFileModes.OtherRead)
        .Build();

    public string SuperuserConnectionString => _container.GetConnectionString();

    public string MigratorConnectionString => WithUser("berich_migrator", _migratorPassword);

    public string AppConnectionString => WithUser("berich_app", _appPassword);

    public virtual async ValueTask InitializeAsync()
    {
        await _container.StartAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Stops the container, as if the database went down. It is not started again.</summary>
    public async Task StopAsync()
    {
        await _container.StopAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>The image declared in compose.yaml, so tests and local setup never drift apart.</summary>
    public static string ComposeImage()
    {
        string compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));
        return ImageLine().Match(compose).Groups["image"].Value;
    }

    public static async Task<T?> QueryScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        object? value = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        return value is null or DBNull ? default : (T)value;
    }

    public static async Task<int> ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Columns, indexes, grants and owners of every non-system schema, the applied migrations
    /// and the rows of audit_log: anything a repeated migration could change.
    /// </summary>
    public async Task<string> SchemaSnapshotAsync()
    {
        return await QueryScalarAsync<string>(SuperuserConnectionString, """
            SELECT coalesce(string_agg(line, E'\n' ORDER BY line), '')
            FROM (
                SELECT 'column ' || table_schema || '.' || table_name || '.' || column_name || ' ' || data_type || ' ' || is_nullable AS line
                FROM information_schema.columns
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'index ' || schemaname || '.' || indexname || ' ' || indexdef
                FROM pg_indexes
                WHERE schemaname NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'grant ' || table_schema || '.' || table_name || ' ' || grantee || ' ' || privilege_type
                FROM information_schema.table_privileges
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'schema ' || nspname || ' ' || nspowner::regrole::text || ' ' || coalesce(nspacl::text, '')
                FROM pg_namespace
                WHERE nspname NOT LIKE 'pg\_%' AND nspname <> 'information_schema'
                UNION ALL
                SELECT 'migration ' || "MigrationId"
                FROM app.__ef_migrations_history
                UNION ALL
                SELECT 'audit_log rows ' || count(*)
                FROM app.audit_log
            ) AS snapshot
            """) ?? string.Empty;
    }

    /// <summary>Removes the user, if the table exists, so each test starts without one.</summary>
    public Task ResetUsersAsync()
    {
        return ExecuteAsync(SuperuserConnectionString, """
            DO $$
            BEGIN
                IF to_regclass('app.users') IS NOT NULL THEN
                    TRUNCATE app.users CASCADE;
                END IF;
            END
            $$
            """);
    }

    /// <summary>Empties audit_log, so each test reads only its own records. Only the superuser can.</summary>
    public Task ResetAuditLogAsync()
    {
        return ExecuteAsync(SuperuserConnectionString, "TRUNCATE app.audit_log");
    }

    private string WithUser(string username, string password)
    {
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Username = username,
            Password = password,
            Pooling = false,
        }.ConnectionString;
    }

    [GeneratedRegex(@"^\s*image:\s*(?<image>\S+)\s*$", RegexOptions.Multiline)]
    private static partial Regex ImageLine();
}

/// <summary>A database where <c>db migrate</c> already ran.</summary>
public sealed class MigratedPostgresDatabase : PostgresDatabase
{
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();

        int exitCode = await ApiCommand.RunAsync("db", "migrate", $"--ConnectionStrings:Migrator={MigratorConnectionString}");
        Assert.Equal(0, exitCode);
    }
}

[CollectionDefinition(Name)]
public sealed class MigratedDatabaseDefinition : ICollectionFixture<MigratedPostgresDatabase>
{
    public const string Name = "Migrated database";
}
