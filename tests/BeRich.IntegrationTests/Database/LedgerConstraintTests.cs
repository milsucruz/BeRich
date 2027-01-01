using Npgsql;

namespace BeRich.IntegrationTests.Database;

[Collection(MigratedDatabaseDefinition.Name)]
public class LedgerConstraintTests(MigratedPostgresDatabase database)
{
    // 2.1: an entry points to an account or a category, never both, and is not zero.
    [Theory]
    [InlineData(true, true, 10, "ck_entries_account_or_category")]
    [InlineData(false, false, 10, "ck_entries_account_or_category")]
    [InlineData(true, false, 0, "ck_entries_amount")]
    public async Task An_invalid_entry_is_refused(bool hasAccount, bool hasCategory, int amount, string constraint)
    {
        Guid accountId = Guid.CreateVersion7();
        Guid categoryId = Guid.CreateVersion7();
        Guid transactionId = Guid.CreateVersion7();
        string sql = string.Concat(
            LedgerSql.InsertAccount(accountId),
            LedgerSql.InsertCategory(categoryId),
            LedgerSql.InsertTransaction(transactionId),
            LedgerSql.InsertEntry(transactionId, hasAccount ? accountId : null, hasCategory ? categoryId : null, amount));

        PostgresException error = await Assert.ThrowsAsync<PostgresException>(
            () => PostgresDatabase.ExecuteAsync(database.AppConnectionString, sql));

        Assert.Equal(constraint, error.ConstraintName);
    }

    // 2.1: the account or category of an entry must exist. The pair is balanced, so only that is wrong.
    [Theory]
    [InlineData(true, "fk_entries_accounts")]
    [InlineData(false, "fk_entries_categories")]
    public async Task An_entry_pointing_to_nothing_is_refused(bool missingAccount, string constraint)
    {
        SeededExpense expense = await SeededExpense.CreateAsync(database.AppConnectionString);
        Guid accountId = missingAccount ? Guid.CreateVersion7() : expense.AccountId;
        Guid categoryId = missingAccount ? expense.CategoryId : Guid.CreateVersion7();

        PostgresException error = await Assert.ThrowsAsync<PostgresException>(
            () => PostgresDatabase.ExecuteAsync(database.AppConnectionString, string.Concat(
                LedgerSql.InsertEntry(expense.TransactionId, accountId, null, -1m),
                LedgerSql.InsertEntry(expense.TransactionId, null, categoryId, 1m))));

        Assert.Equal(constraint, error.ConstraintName);
    }

    // docs/database.md: a benefit account cannot be a reserve and only BRL exists; 2.5: only the types
    // of this stage. Each statement breaks a single constraint.
    [Theory]
    [InlineData("accounts", "type = 'benefit', is_emergency_reserve = true", "ck_accounts_emergency_reserve")]
    [InlineData("accounts", "type = 'credit_card'", "ck_accounts_type")]
    [InlineData("accounts", "currency = 'USD'", "ck_accounts_currency")]
    [InlineData("categories", "kind = 'investment_result'", "ck_categories_kind")]
    [InlineData("transactions", "kind = 'reversal'", "ck_transactions_kind")]
    [InlineData("transactions", "source = 'other'", "ck_transactions_source")]
    public async Task An_invalid_value_is_refused(string table, string change, string constraint)
    {
        SeededExpense expense = await SeededExpense.CreateAsync(database.AppConnectionString);
        Guid id = table switch
        {
            "accounts" => expense.AccountId,
            "categories" => expense.CategoryId,
            _ => expense.TransactionId,
        };

        // As the owner of the tables: berich_app may not update some of these columns.
        PostgresException error = await Assert.ThrowsAsync<PostgresException>(
            () => PostgresDatabase.ExecuteAsync(
                database.MigratorConnectionString,
                $"UPDATE spending.{table} SET {change} WHERE id = '{id}'"));

        Assert.Equal(constraint, error.ConstraintName);
    }
}
