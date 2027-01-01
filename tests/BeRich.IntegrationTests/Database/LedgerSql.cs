using System.Globalization;

using Npgsql;

namespace BeRich.IntegrationTests.Database;

/// <summary>Writes ledger rows with plain SQL, going around the domain.</summary>
internal static class LedgerSql
{
    public const string CheckViolation = "23514";

    public static string InsertAccount(Guid id, string type = "checking", bool isEmergencyReserve = false) => $"""
        INSERT INTO spending.accounts (id, name, type, currency, opened_on, is_emergency_reserve, is_system, created_at)
        VALUES ('{id}', 'Test account', '{type}', 'BRL', '2027-01-01', {(isEmergencyReserve ? "true" : "false")}, false, now());
        """;

    public static string InsertCategory(Guid id) => $"""
        INSERT INTO spending.categories (id, name, kind, is_essential, accepts_benefit, is_system, created_at)
        VALUES ('{id}', 'Test category', 'expense', false, false, false, now());
        """;

    public static string InsertTransaction(Guid id) => $"""
        INSERT INTO spending.transactions (id, occurred_on, description, kind, source, created_at)
        VALUES ('{id}', '2027-01-10', 'Test transaction', 'expense', 'manual', now());
        """;

    public static string InsertEntry(Guid transactionId, Guid? accountId, Guid? categoryId, decimal amount) => $"""
        INSERT INTO spending.entries (id, transaction_id, account_id, category_id, amount)
        VALUES ('{Guid.CreateVersion7()}', '{transactionId}', {Quote(accountId)}, {Quote(categoryId)}, {amount.ToString(CultureInfo.InvariantCulture)});
        """;

    /// <summary>
    /// Runs the statements in one database transaction and commits it. The statements must succeed:
    /// what is returned is the error of the commit, or null when it was accepted.
    /// </summary>
    public static async Task<PostgresException?> CommitAsync(string connectionString, string sql)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using NpgsqlCommand command = new(sql, connection, transaction);

        Exception? statementError = await Record.ExceptionAsync(() => command.ExecuteNonQueryAsync(cancellationToken));
        Assert.Null(statementError);

        Exception? commitError = await Record.ExceptionAsync(() => transaction.CommitAsync(cancellationToken));
        return commitError is null ? null : Assert.IsType<PostgresException>(commitError);
    }

    private static string Quote(Guid? id) => id is null ? "NULL" : $"'{id}'";
}

/// <summary>A balanced expense of 100, with the ids needed to try to change it.</summary>
internal sealed record SeededExpense(Guid AccountId, Guid CategoryId, Guid TransactionId)
{
    public static async Task<SeededExpense> CreateAsync(string connectionString)
    {
        SeededExpense expense = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        PostgresException? error = await LedgerSql.CommitAsync(connectionString, string.Concat(
            LedgerSql.InsertAccount(expense.AccountId),
            LedgerSql.InsertCategory(expense.CategoryId),
            LedgerSql.InsertTransaction(expense.TransactionId),
            LedgerSql.InsertEntry(expense.TransactionId, expense.AccountId, null, -100m),
            LedgerSql.InsertEntry(expense.TransactionId, null, expense.CategoryId, 100m)));
        Assert.Null(error);

        return expense;
    }
}
