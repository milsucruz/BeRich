namespace BeRich.IntegrationTests.Database;

public class MigrationCommandTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    // Criterion 1, B6: migrations are applied by a command, and repeating it changes nothing.
    [Fact]
    public async Task Db_migrate_on_an_empty_database_creates_the_tables_and_repeating_it_changes_nothing()
    {
        string connectionArgument = $"--ConnectionStrings:Migrator={database.MigratorConnectionString}";

        int firstExit = await ApiCommand.RunAsync("db", "migrate", connectionArgument);

        Assert.Equal(0, firstExit);
        string? auditLog = await PostgresDatabase.QueryScalarAsync<string>(
            database.SuperuserConnectionString,
            "SELECT to_regclass('app.audit_log')::text");
        Assert.Equal("app.audit_log", auditLog);

        string afterFirstRun = await database.SchemaSnapshotAsync();

        int secondExit = await ApiCommand.RunAsync("db", "migrate", connectionArgument);

        Assert.Equal(0, secondExit);
        Assert.Equal(afterFirstRun, await database.SchemaSnapshotAsync());
    }
}
