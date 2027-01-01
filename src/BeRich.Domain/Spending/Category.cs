namespace BeRich.Domain.Spending;

/// <summary>What money was spent on or came from.</summary>
public sealed class Category
{
    public Category(CategoryDetails details, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(details);

        Id = CategoryId.New();
        Name = details.Name;
        Kind = details.Kind;
        ParentId = details.ParentId;
        IsEssential = details.IsEssential;
        AcceptsBenefit = details.AcceptsBenefit;
        IsSystem = details.IsSystem;
        CreatedAt = createdAt;
    }

    // For EF Core.
    private Category()
    {
        Name = null!;
    }

    public CategoryId Id { get; private set; }

    public string Name { get; private set; }

    public CategoryKind Kind { get; private set; }

    public CategoryId? ParentId { get; private set; }

    public bool IsEssential { get; private set; }

    public bool AcceptsBenefit { get; private set; }

    public bool IsSystem { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
