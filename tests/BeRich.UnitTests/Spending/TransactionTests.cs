using System.Globalization;
using BeRich.Domain.Common;
using BeRich.Domain.Spending;

namespace BeRich.UnitTests.Spending;

public class TransactionTests
{
    private static readonly AccountId _checking = AccountId.New();
    private static readonly AccountId _savings = AccountId.New();
    private static readonly CategoryId _food = CategoryId.New();
    private static readonly CategoryId _leisure = CategoryId.New();
    private static readonly CategoryId _openingBalance = CategoryId.New();

    private static readonly TransactionDetails _details = new(
        new DateOnly(2027, 1, 10),
        "Groceries",
        "Weekly",
        TransactionSource.Manual,
        new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero));

    private static Money AmountOf(decimal amount) => Money.Create(amount).Value;

    private static (AccountId?, CategoryId?, decimal)[] Entries(Transaction transaction) =>
        [.. transaction.Entries.Select(entry => (entry.AccountId, entry.CategoryId, entry.Amount.Amount))];

    // Spec 2.2
    [Fact]
    public void Expense_takes_from_the_account_and_adds_to_the_category()
    {
        Result<Transaction> result = Transaction.Expense(_checking, [new(_food, AmountOf(100))], _details);

        Assert.True(result.IsSuccess);
        Assert.Equal(TransactionKind.Expense, result.Value.Kind);
        Assert.Equal([(_checking, null, -100m), (null, _food, 100m)], Entries(result.Value));
    }

    // Spec 2.2
    [Fact]
    public void Income_adds_to_the_account_and_takes_from_the_category()
    {
        Result<Transaction> result = Transaction.Income(_checking, [new(_food, AmountOf(5000))], _details);

        Assert.True(result.IsSuccess);
        Assert.Equal(TransactionKind.Income, result.Value.Kind);
        Assert.Equal([(_checking, null, 5000m), (null, _food, -5000m)], Entries(result.Value));
    }

    // Spec 2.2
    [Fact]
    public void Refund_returns_to_the_account_and_takes_from_the_expense_category()
    {
        Result<Transaction> result = Transaction.Refund(_checking, [new(_food, AmountOf(30))], _details);

        Assert.True(result.IsSuccess);
        Assert.Equal(TransactionKind.Refund, result.Value.Kind);
        Assert.Equal([(_checking, null, 30m), (null, _food, -30m)], Entries(result.Value));
    }

    // Spec 2.2, G4: a transfer touches no category
    [Fact]
    public void Transfer_moves_between_accounts_without_a_category()
    {
        Result<Transaction> result = Transaction.Transfer(_checking, _savings, AmountOf(500), _details);

        Assert.True(result.IsSuccess);
        Assert.Equal(TransactionKind.Transfer, result.Value.Kind);
        Assert.Equal([(_checking, null, -500m), (_savings, null, 500m)], Entries(result.Value));
    }

    // Spec 2.2
    [Theory]
    [InlineData(1000)]
    [InlineData(-250)]
    public void Opening_gives_the_account_the_sign_of_the_balance(int balance)
    {
        Transaction transaction = Transaction.Opening(_checking, _openingBalance, AmountOf(balance), _details);

        Assert.Equal(TransactionKind.Opening, transaction.Kind);
        Assert.Equal([(_checking, null, balance), (null, _openingBalance, -balance)], Entries(transaction));
    }

    // Spec 2.6: a zero balance creates no transaction, so asking for one is a bug of the caller
    [Fact]
    public void Opening_refuses_a_zero_balance()
    {
        Assert.Throws<ArgumentException>(
            () => Transaction.Opening(_checking, _openingBalance, AmountOf(0), _details));
    }

    // Spec 2.14
    [Fact]
    public void Expense_can_be_split_across_categories()
    {
        Result<Transaction> result = Transaction.Expense(
            _checking, [new(_food, AmountOf(60.10m)), new(_leisure, AmountOf(39.90m))], _details);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [(_checking, null, -100m), (null, _food, 60.10m), (null, _leisure, 39.90m)],
            Entries(result.Value));
    }

    [Fact]
    public void Expense_keeps_the_details()
    {
        Result<Transaction> result = Transaction.Expense(_checking, [new(_food, AmountOf(100))], _details);

        Assert.True(result.IsSuccess);
        Transaction transaction = result.Value;
        Assert.Equal(7, transaction.Id.Value.Version);
        Assert.Equal(
            _details,
            new TransactionDetails(
                transaction.OccurredOn, transaction.Description, transaction.Notes, transaction.Source, transaction.CreatedAt));
    }

    // docs/database.md: ids are UUID v7
    [Fact]
    public void Each_entry_gets_its_own_version_7_id()
    {
        Transaction transaction = Transaction.Opening(_checking, _openingBalance, AmountOf(10), _details);

        Assert.All(transaction.Entries, entry => Assert.Equal(7, entry.Id.Version));
        Assert.Equal(transaction.Entries.Count, transaction.Entries.Select(entry => entry.Id).Distinct().Count());
    }

    // docs/database.md: ids are UUID v7
    [Fact]
    public void New_account_and_category_ids_are_version_7()
    {
        Assert.Equal(7, AccountId.New().Value.Version);
        Assert.Equal(7, CategoryId.New().Value.Version);
    }

    // Spec 2.2: informed amounts are greater than zero
    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void An_informed_amount_that_is_not_positive_is_rejected(int amount)
    {
        CategoryAmount[] lines = [new(_food, AmountOf(100)), new(_leisure, AmountOf(amount))];

        Result<Transaction>[] results =
        [
            Transaction.Expense(_checking, lines, _details),
            Transaction.Income(_checking, lines, _details),
            Transaction.Refund(_checking, lines, _details),
            Transaction.Transfer(_checking, _savings, AmountOf(amount), _details),
        ];

        Assert.All(results, result => Assert.Equal("transaction.invalid_amount", result.Error?.Code));
    }

    // Spec 2.2
    [Fact]
    public void Transfer_to_the_same_account_is_rejected()
    {
        Result<Transaction> result = Transaction.Transfer(_checking, _checking, AmountOf(10), _details);

        Assert.Equal("transaction.same_account", result.Error?.Code);
    }

    // Spec 2.3: the total must fit too
    [Fact]
    public void A_total_that_does_not_fit_is_rejected()
    {
        CategoryAmount[] lines = [new(_food, AmountOf(99999999999999999.99m)), new(_leisure, AmountOf(0.01m))];

        Result<Transaction> result = Transaction.Expense(_checking, lines, _details);

        Assert.Equal("money.out_of_range", result.Error?.Code);
    }

    [Fact]
    public void A_transaction_without_lines_is_a_bug()
    {
        Assert.Throws<ArgumentException>(() => Transaction.Expense(_checking, [], _details));
    }

    // Spec 2.1
    [Fact]
    public void Create_accepts_entries_that_add_up_to_zero()
    {
        Transaction transaction = Transaction.Create(
            TransactionKind.Transfer,
            _details,
            [EntryDraft.ForAccount(_checking, AmountOf(-10)), EntryDraft.ForAccount(_savings, AmountOf(10))]);

        Assert.Equal([(_checking, null, -10m), (_savings, null, 10m)], Entries(transaction));
    }

    // Spec 2.1
    [Theory]
    [InlineData("9.99")]
    [InlineData("10.01")]
    public void Create_refuses_entries_that_do_not_add_up_to_zero(string incoming)
    {
        Money amount = AmountOf(decimal.Parse(incoming, CultureInfo.InvariantCulture));

        Assert.Throws<ArgumentException>(() => Transaction.Create(
            TransactionKind.Transfer,
            _details,
            [EntryDraft.ForAccount(_checking, AmountOf(-10)), EntryDraft.ForAccount(_savings, amount)]));
    }

    // Spec 2.1: at least two entries
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Create_refuses_fewer_than_two_entries(int count)
    {
        EntryDraft[] entries = [.. Enumerable.Repeat(EntryDraft.ForAccount(_checking, AmountOf(10)), count)];

        Assert.Throws<ArgumentException>(
            () => Transaction.Create(TransactionKind.Transfer, _details, entries));
    }

    // Spec 2.1: no entry with a zero amount
    [Fact]
    public void Create_refuses_a_zero_entry()
    {
        Assert.Throws<ArgumentException>(() => Transaction.Create(
            TransactionKind.Transfer,
            _details,
            [
                EntryDraft.ForAccount(_checking, AmountOf(-10)),
                EntryDraft.ForAccount(_savings, AmountOf(10)),
                EntryDraft.ForCategory(_food, AmountOf(0)),
            ]));
    }
}
