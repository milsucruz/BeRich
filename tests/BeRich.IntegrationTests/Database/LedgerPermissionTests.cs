using Npgsql;

namespace BeRich.IntegrationTests.Database;

[Collection(MigratedDatabaseDefinition.Name)]
public class LedgerPermissionTests(MigratedPostgresDatabase database)
{
    private const string _insufficientPrivilege = "42501";

    // Criterion 12, docs/security.md: berich_app only updates description, notes and category_id, and deletes nothing.
    [Theory]
    [InlineData("UPDATE spending.entries SET amount = amount * 2")]
    [InlineData("UPDATE spending.entries SET account_id = account_id")]
    [InlineData("UPDATE spending.entries SET transaction_id = transaction_id")]
    [InlineData("UPDATE spending.transactions SET occurred_on = occurred_on")]
    [InlineData("UPDATE spending.transactions SET kind = kind")]
    [InlineData("UPDATE spending.transactions SET source = source")]
    [InlineData("DELETE FROM spending.entries")]
    [InlineData("DELETE FROM spending.transactions")]
    [InlineData("DELETE FROM spending.accounts")]
    [InlineData("DELETE FROM spending.categories")]
    [InlineData("TRUNCATE spending.entries")]
    [InlineData("ALTER TABLE spending.entries DISABLE TRIGGER ALL")]
    [InlineData("CREATE TABLE spending.intruder (id int)")]
    public async Task App_user_is_refused(string sql)
    {
        PostgresException error = await Assert.ThrowsAsync<PostgresException>(
            () => PostgresDatabase.ExecuteAsync(database.AppConnectionString, sql));

        Assert.Equal(_insufficientPrivilege, error.SqlState);
    }

    // docs/security.md: the exact columns berich_app may update, so a wider grant is noticed.
    [Fact]
    public async Task App_user_updates_only_these_ledger_columns()
    {
        string? columns = await PostgresDatabase.QueryScalarAsync<string>(database.SuperuserConnectionString, """
            SELECT string_agg(table_name || '.' || column_name, ', ' ORDER BY table_name, column_name)
            FROM information_schema.column_privileges
            WHERE grantee = 'berich_app' AND privilege_type = 'UPDATE'
                AND table_schema = 'spending' AND table_name IN ('transactions', 'entries')
            """);

        Assert.Equal("entries.category_id, transactions.description, transactions.notes", columns);
    }

    // G3: what can be edited. Accounts and categories are renamed and archived.
    [Theory]
    [InlineData("UPDATE spending.transactions SET description = 'Edited', notes = 'Edited'")]
    [InlineData("UPDATE spending.entries SET category_id = category_id WHERE category_id IS NOT NULL")]
    [InlineData("UPDATE spending.accounts SET name = name, archived_at = archived_at")]
    [InlineData("UPDATE spending.categories SET name = name, archived_at = archived_at")]
    public async Task App_user_can_edit(string sql)
    {
        await SeededExpense.CreateAsync(database.AppConnectionString);

        Exception? error = await Record.ExceptionAsync(
            () => PostgresDatabase.ExecuteAsync(database.AppConnectionString, sql));

        Assert.Null(error);
    }
}
