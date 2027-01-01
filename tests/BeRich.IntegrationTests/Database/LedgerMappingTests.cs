using BeRich.Domain.Common;
using BeRich.Domain.Spending;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.EntityFrameworkCore;

namespace BeRich.IntegrationTests.Database;

[Collection(MigratedDatabaseDefinition.Name)]
public class LedgerMappingTests(MigratedPostgresDatabase database)
{
    private static readonly DateTimeOffset _createdAt = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_transaction_saved_by_the_app_user_is_read_back_unchanged()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Account account = new("VR", AccountType.Benefit, new DateOnly(2027, 1, 1), _createdAt);
        Category parent = new(new CategoryDetails("Food", CategoryKind.Expense, null, true, true, false), _createdAt);
        Category category = new(new CategoryDetails("Lunch", CategoryKind.Expense, parent.Id, true, true, false), _createdAt);
        Transaction saved = Transaction.Expense(
            account.Id,
            [new CategoryAmount(category.Id, Money.Create(40.50m).Value)],
            new TransactionDetails(new DateOnly(2027, 1, 10), "Lunch", "With the team", TransactionSource.Manual, _createdAt)).Value;

        Exception? error = await Record.ExceptionAsync(async () =>
        {
            await using AppDbContext context = CreateContext();
            context.AddRange(account, parent, category, saved);
            await context.SaveChangesAsync(cancellationToken);
        });
        Assert.Null(error);

        await using AppDbContext reader = CreateContext();
        Account readAccount = await reader.Set<Account>().SingleAsync(item => item.Id == account.Id, cancellationToken);
        Category readCategory = await reader.Set<Category>().SingleAsync(item => item.Id == category.Id, cancellationToken);
        Transaction read = await reader.Set<Transaction>()
            .Include(item => item.Entries)
            .SingleAsync(item => item.Id == saved.Id, cancellationToken);

        Assert.Equivalent(account, readAccount, strict: true);
        Assert.Equivalent(category, readCategory, strict: true);
        Assert.Equivalent(saved, read, strict: true);

        // docs/database.md: the values stored are lowercase text.
        string? stored = await PostgresDatabase.QueryScalarAsync<string>(database.AppConnectionString, $"""
            SELECT concat_ws(' ', a.type, c.kind, t.kind, t.source)
            FROM spending.accounts a, spending.categories c, spending.transactions t
            WHERE a.id = '{account.Id.Value}' AND c.id = '{category.Id.Value}' AND t.id = '{saved.Id.Value}'
            """);
        Assert.Equal("benefit expense expense manual", stored);
    }

    // Every enum value is stored as the text of docs/database.md and read back.
    [Theory]
    [InlineData(AccountType.Checking, "checking")]
    [InlineData(AccountType.Savings, "savings")]
    [InlineData(AccountType.Cash, "cash")]
    [InlineData(AccountType.Benefit, "benefit")]
    public async Task Every_account_type_is_stored_as_text(AccountType type, string text)
    {
        Account account = new("Any", type, new DateOnly(2027, 1, 1), _createdAt);

        await SaveAsync(account);

        await using AppDbContext reader = CreateContext();
        Account read = await reader.Set<Account>().SingleAsync(item => item.Id == account.Id, TestContext.Current.CancellationToken);
        Assert.Equal(type, read.Type);
        Assert.Equal(text, await StoredAsync("type", "accounts", account.Id.Value));
    }

    [Theory]
    [InlineData(CategoryKind.Expense, "expense")]
    [InlineData(CategoryKind.Income, "income")]
    [InlineData(CategoryKind.Equity, "equity")]
    public async Task Every_category_kind_is_stored_as_text(CategoryKind kind, string text)
    {
        Category category = new(new CategoryDetails("Any", kind, null, false, false, false), _createdAt);

        await SaveAsync(category);

        await using AppDbContext reader = CreateContext();
        Category read = await reader.Set<Category>().SingleAsync(item => item.Id == category.Id, TestContext.Current.CancellationToken);
        Assert.Equal(kind, read.Kind);
        Assert.Equal(text, await StoredAsync("kind", "categories", category.Id.Value));
    }

    [Theory]
    [InlineData(TransactionKind.Expense, "expense", TransactionSource.Manual, "manual")]
    [InlineData(TransactionKind.Income, "income", TransactionSource.Import, "import")]
    [InlineData(TransactionKind.Refund, "refund", TransactionSource.Recurrence, "recurrence")]
    [InlineData(TransactionKind.Transfer, "transfer", TransactionSource.Investments, "investments")]
    [InlineData(TransactionKind.Opening, "opening", TransactionSource.Lending, "lending")]
    public async Task Every_transaction_kind_and_source_is_stored_as_text(
        TransactionKind kind, string kindText, TransactionSource source, string sourceText)
    {
        Account first = new("First", AccountType.Checking, new DateOnly(2027, 1, 1), _createdAt);
        Account second = new("Second", AccountType.Savings, new DateOnly(2027, 1, 1), _createdAt);
        Money amount = Money.Create(1m).Value;
        Transaction transaction = Transaction.Create(
            kind,
            new TransactionDetails(new DateOnly(2027, 1, 10), "Any", null, source, _createdAt),
            [EntryDraft.ForAccount(first.Id, amount.Negate()), EntryDraft.ForAccount(second.Id, amount)]);

        await SaveAsync(first, second, transaction);

        await using AppDbContext reader = CreateContext();
        Transaction read = await reader.Set<Transaction>().SingleAsync(item => item.Id == transaction.Id, TestContext.Current.CancellationToken);
        Assert.Equal((kind, source), (read.Kind, read.Source));
        Assert.Equal(kindText, await StoredAsync("kind", "transactions", transaction.Id.Value));
        Assert.Equal(sourceText, await StoredAsync("source", "transactions", transaction.Id.Value));
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using AppDbContext context = CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task<string?> StoredAsync(string column, string table, Guid id) =>
        PostgresDatabase.QueryScalarAsync<string>(
            database.AppConnectionString,
            $"SELECT {column} FROM spending.{table} WHERE id = '{id}'");

    private AppDbContext CreateContext()
    {
        DbContextOptionsBuilder<AppDbContext> options = new();
        AppDbContext.ConfigureNpgsql(options, database.AppConnectionString);
        return new AppDbContext(options.Options);
    }
}
