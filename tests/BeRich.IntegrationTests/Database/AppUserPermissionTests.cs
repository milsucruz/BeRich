using Npgsql;

namespace BeRich.IntegrationTests.Database;

[Collection(MigratedDatabaseDefinition.Name)]
public class AppUserPermissionTests(MigratedPostgresDatabase database)
{
    private const string _insufficientPrivilege = "42501";

    // B7: berich_app can insert into and read audit_log.
    [Fact]
    public async Task App_user_can_insert_into_and_read_the_audit_log()
    {
        var id = Guid.CreateVersion7();

        int inserted = await PostgresDatabase.ExecuteAsync(database.AppConnectionString, $"""
            INSERT INTO app.audit_log (id, occurred_at, actor, action, entity, entity_id, changes)
            VALUES ('{id}', now(), 'system', 'test.inserted', 'test', '1', '{"{}"}')
            """);
        string? action = await PostgresDatabase.QueryScalarAsync<string>(
            database.AppConnectionString,
            $"SELECT action FROM app.audit_log WHERE id = '{id}'");

        Assert.Equal(1, inserted);
        Assert.Equal("test.inserted", action);
    }

    // Criterion 13, B7: berich_app cannot create or change tables, nor change audit_log.
    [Theory]
    [InlineData("CREATE TABLE app.intruder (id int)")]
    [InlineData("CREATE TABLE public.intruder (id int)")]
    [InlineData("CREATE TEMPORARY TABLE intruder (id int)")]
    [InlineData("CREATE SCHEMA intruder")]
    [InlineData("ALTER TABLE app.audit_log ADD COLUMN intruder int")]
    [InlineData("DROP TABLE app.audit_log")]
    [InlineData("UPDATE app.audit_log SET actor = 'intruder'")]
    [InlineData("DELETE FROM app.audit_log")]
    [InlineData("TRUNCATE app.audit_log")]
    [InlineData("SELECT count(*) FROM app.__ef_migrations_history")]
    [InlineData("DELETE FROM app.__ef_migrations_history")]
    public async Task App_user_is_refused(string sql)
    {
        PostgresException error = await Assert.ThrowsAsync<PostgresException>(
            () => PostgresDatabase.ExecuteAsync(database.AppConnectionString, sql));

        Assert.Equal(_insufficientPrivilege, error.SqlState);
    }
}
