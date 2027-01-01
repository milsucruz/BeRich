namespace BeRich.IntegrationTests.Database;

[Collection(MigratedDatabaseDefinition.Name)]
public class DatabaseRoleTests(MigratedPostgresDatabase database)
{
    // B5: berich_migrator owns the objects created by the migrations.
    [Theory]
    [InlineData("SELECT nspowner::regrole::text FROM pg_namespace WHERE nspname = 'app'")]
    [InlineData("SELECT relowner::regrole::text FROM pg_class WHERE oid = to_regclass('app.audit_log')")]
    [InlineData("SELECT relowner::regrole::text FROM pg_class WHERE oid = to_regclass('app.__ef_migrations_history')")]
    [InlineData("SELECT nspowner::regrole::text FROM pg_namespace WHERE nspname = 'spending'")]
    [InlineData("SELECT relowner::regrole::text FROM pg_class WHERE oid = to_regclass('spending.accounts')")]
    [InlineData("SELECT relowner::regrole::text FROM pg_class WHERE oid = to_regclass('spending.categories')")]
    [InlineData("SELECT relowner::regrole::text FROM pg_class WHERE oid = to_regclass('spending.transactions')")]
    [InlineData("SELECT relowner::regrole::text FROM pg_class WHERE oid = to_regclass('spending.entries')")]
    public async Task Migrator_owns_the_objects(string ownerQuery)
    {
        string? owner = await PostgresDatabase.QueryScalarAsync<string>(database.SuperuserConnectionString, ownerQuery);

        Assert.Equal("berich_migrator", owner);
    }

    // B5: neither user can escalate beyond its own database objects.
    [Theory]
    [InlineData("berich_migrator")]
    [InlineData("berich_app")]
    public async Task Users_have_no_cluster_wide_powers(string role)
    {
        bool? powerful = await PostgresDatabase.QueryScalarAsync<bool?>(
            database.SuperuserConnectionString,
            $"SELECT rolsuper OR rolcreatedb OR rolcreaterole OR rolbypassrls FROM pg_roles WHERE rolname = '{role}'");

        Assert.False(powerful);
    }
}
