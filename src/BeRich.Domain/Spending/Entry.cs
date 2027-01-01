using BeRich.Domain.Common;

namespace BeRich.Domain.Spending;

/// <summary>A signed amount on an account or a category: positive goes in, negative goes out.</summary>
public sealed class Entry
{
    internal Entry(EntryDraft draft)
    {
        Id = Guid.CreateVersion7();
        AccountId = draft.AccountId;
        CategoryId = draft.CategoryId;
        Amount = draft.Amount;
    }

    // For EF Core.
    private Entry()
    {
    }

    public Guid Id { get; private set; }

    public AccountId? AccountId { get; private set; }

    public CategoryId? CategoryId { get; private set; }

    public Money Amount { get; private set; }
}
