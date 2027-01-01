using BeRich.Domain.Common;

namespace BeRich.Domain.Spending;

/// <summary>An entry still to be posted. It points to an account or to a category, never both.</summary>
public sealed record EntryDraft
{
    private EntryDraft(AccountId? accountId, CategoryId? categoryId, Money amount)
    {
        AccountId = accountId;
        CategoryId = categoryId;
        Amount = amount;
    }

    public AccountId? AccountId { get; }

    public CategoryId? CategoryId { get; }

    public Money Amount { get; }

    public static EntryDraft ForAccount(AccountId accountId, Money amount) => new(accountId, null, amount);

    public static EntryDraft ForCategory(CategoryId categoryId, Money amount) => new(null, categoryId, amount);
}
