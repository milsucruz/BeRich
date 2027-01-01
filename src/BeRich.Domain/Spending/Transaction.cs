using BeRich.Domain.Common;

namespace BeRich.Domain.Spending;

public sealed class Transaction
{
    private readonly List<Entry> _entries = [];

    private Transaction(TransactionKind kind, TransactionDetails details)
    {
        Id = TransactionId.New();
        Kind = kind;
        OccurredOn = details.OccurredOn;
        Description = details.Description;
        Notes = details.Notes;
        Source = details.Source;
        CreatedAt = details.CreatedAt;
    }

    // For EF Core.
    private Transaction()
    {
        Description = null!;
    }

    public TransactionId Id { get; private set; }

    public TransactionKind Kind { get; private set; }

    public DateOnly OccurredOn { get; private set; }

    public string Description { get; private set; }

    public string? Notes { get; private set; }

    public TransactionSource Source { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<Entry> Entries => _entries.AsReadOnly();

    /// <summary>
    /// Any set of entries that adds up to zero. It does not apply the signs of a kind: the other factories do.
    /// Breaking an invariant here is a bug of the caller, not a business failure, so it throws.
    /// </summary>
    public static Transaction Create(TransactionKind kind, TransactionDetails details, IReadOnlyCollection<EntryDraft> entries)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(entries);

        if (entries.Count < 2)
        {
            throw new ArgumentException("A transaction needs at least two entries.", nameof(entries));
        }

        if (entries.Any(entry => entry.Amount.Amount == 0))
        {
            throw new ArgumentException("An entry cannot be zero.", nameof(entries));
        }

        if (entries.Sum(entry => entry.Amount.Amount) != 0)
        {
            throw new ArgumentException("The entries must add up to zero.", nameof(entries));
        }

        Transaction transaction = new Transaction(kind, details);
        transaction._entries.AddRange(entries.Select(draft => new Entry(draft)));

        return transaction;
    }

    public static Result<Transaction> Expense(AccountId accountId, IReadOnlyCollection<CategoryAmount> lines, TransactionDetails details) =>
        AgainstCategories(TransactionKind.Expense, accountId, lines, details);

    public static Result<Transaction> Income(AccountId accountId, IReadOnlyCollection<CategoryAmount> lines, TransactionDetails details) =>
        AgainstCategories(TransactionKind.Income, accountId, lines, details);

    public static Result<Transaction> Refund(AccountId accountId, IReadOnlyCollection<CategoryAmount> lines, TransactionDetails details) =>
        AgainstCategories(TransactionKind.Refund, accountId, lines, details);

    public static Result<Transaction> Transfer(AccountId fromAccountId, AccountId toAccountId, Money amount, TransactionDetails details)
    {
        if (amount.Amount <= 0)
        {
            return Result.Failure<Transaction>(TransactionErrors.InvalidAmount);
        }

        if (fromAccountId == toAccountId)
        {
            return Result.Failure<Transaction>(TransactionErrors.SameAccount);
        }

        return Result.Success(Create(
            TransactionKind.Transfer,
            details,
            [EntryDraft.ForAccount(fromAccountId, amount.Negate()), EntryDraft.ForAccount(toAccountId, amount)]));
    }

    /// <summary>The account gets the sign of the balance. A zero balance has no transaction.</summary>
    public static Transaction Opening(AccountId accountId, CategoryId openingCategoryId, Money balance, TransactionDetails details) =>
        Create(
            TransactionKind.Opening,
            details,
            [EntryDraft.ForAccount(accountId, balance), EntryDraft.ForCategory(openingCategoryId, balance.Negate())]);

    private static Result<Transaction> AgainstCategories(
        TransactionKind kind,
        AccountId accountId,
        IReadOnlyCollection<CategoryAmount> lines,
        TransactionDetails details)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count == 0)
        {
            throw new ArgumentException("At least one category line is required.", nameof(lines));
        }

        if (lines.Any(line => line.Amount.Amount <= 0))
        {
            return Result.Failure<Transaction>(TransactionErrors.InvalidAmount);
        }

        Result<Money> total = Money.Create(lines.Sum(line => line.Amount.Amount));

        if (!total.IsSuccess)
        {
            return Result.Failure<Transaction>(total.Error);
        }

        // An expense takes money from the account; income and refund bring it in.
        bool moneyComesIn = kind != TransactionKind.Expense;

        EntryDraft account = EntryDraft.ForAccount(accountId, moneyComesIn ? total.Value : total.Value.Negate());

        IEnumerable<EntryDraft> categories = lines.Select(line =>
            EntryDraft.ForCategory(line.CategoryId, moneyComesIn ? line.Amount.Negate() : line.Amount));

        return Result.Success(Create(kind, details, [account, .. categories]));
    }
}
