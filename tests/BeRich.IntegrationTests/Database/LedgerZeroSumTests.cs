using System.Globalization;

using Npgsql;

namespace BeRich.IntegrationTests.Database;

[Collection(MigratedDatabaseDefinition.Name)]
public class LedgerZeroSumTests(MigratedPostgresDatabase database)
{
    // 2.1: the sum is only checked at commit, so the first entry alone is not refused.
    [Fact]
    public async Task Entries_that_add_up_to_zero_are_accepted()
    {
        SeededExpense expense = await SeededExpense.CreateAsync(database.AppConnectionString);

        long entries = await PostgresDatabase.QueryScalarAsync<long>(
            database.AppConnectionString,
            $"SELECT count(*) FROM spending.entries WHERE transaction_id = '{expense.TransactionId}'");

        Assert.Equal(2, entries);
    }

    // Criterion 11
    [Theory]
    [InlineData("99.99")]
    [InlineData("100.01")]
    public async Task Entries_that_do_not_add_up_to_zero_are_refused_on_commit(string incoming)
    {
        Guid accountId = Guid.CreateVersion7();
        Guid categoryId = Guid.CreateVersion7();
        Guid transactionId = Guid.CreateVersion7();

        PostgresException? error = await LedgerSql.CommitAsync(database.AppConnectionString, string.Concat(
            LedgerSql.InsertAccount(accountId),
            LedgerSql.InsertCategory(categoryId),
            LedgerSql.InsertTransaction(transactionId),
            LedgerSql.InsertEntry(transactionId, accountId, null, -100m),
            LedgerSql.InsertEntry(transactionId, null, categoryId, decimal.Parse(incoming, CultureInfo.InvariantCulture))));

        Assert.Equal(LedgerSql.CheckViolation, error?.SqlState);
    }

    // 2.1: even the owner of the tables cannot unbalance a transaction.
    [Theory]
    [InlineData("UPDATE spending.entries SET amount = amount - 1 WHERE transaction_id = '{0}' AND account_id IS NOT NULL")]
    [InlineData("DELETE FROM spending.entries WHERE transaction_id = '{0}' AND account_id IS NOT NULL")]
    public async Task Changing_or_removing_one_entry_is_refused_on_commit(string sql)
    {
        SeededExpense expense = await SeededExpense.CreateAsync(database.AppConnectionString);

        PostgresException? error = await LedgerSql.CommitAsync(
            database.MigratorConnectionString,
            string.Format(CultureInfo.InvariantCulture, sql, expense.TransactionId));

        Assert.Equal(LedgerSql.CheckViolation, error?.SqlState);
    }

    // 2.1: the same for the transaction the entry joins. Here only the destination is wrong.
    [Fact]
    public async Task Moving_an_entry_checks_the_transaction_it_joins()
    {
        SeededExpense source = await SeededExpense.CreateAsync(database.AppConnectionString);
        SeededExpense target = await SeededExpense.CreateAsync(database.AppConnectionString);

        PostgresException? error = await LedgerSql.CommitAsync(database.MigratorConnectionString, string.Concat(
            $"UPDATE spending.entries SET transaction_id = '{target.TransactionId}' WHERE transaction_id = '{source.TransactionId}' AND account_id IS NOT NULL;",
            LedgerSql.InsertEntry(source.TransactionId, source.AccountId, null, -100m)));

        Assert.Equal(LedgerSql.CheckViolation, error?.SqlState);
    }

    // 2.1: moving entries must check the transaction they leave, not only the one they join.
    // The destination is kept balanced here, so only the source is wrong.
    [Fact]
    public async Task Moving_an_entry_checks_the_transaction_it_leaves()
    {
        SeededExpense source = await SeededExpense.CreateAsync(database.AppConnectionString);
        SeededExpense target = await SeededExpense.CreateAsync(database.AppConnectionString);

        PostgresException? error = await LedgerSql.CommitAsync(database.MigratorConnectionString, string.Concat(
            $"UPDATE spending.entries SET transaction_id = '{target.TransactionId}' WHERE transaction_id = '{source.TransactionId}' AND account_id IS NOT NULL;",
            LedgerSql.InsertEntry(target.TransactionId, null, target.CategoryId, 100m)));

        Assert.Equal(LedgerSql.CheckViolation, error?.SqlState);
    }
}
