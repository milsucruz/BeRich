namespace BeRich.Domain.Spending;

/// <summary>What describes a category.</summary>
public sealed record CategoryDetails(
    string Name,
    CategoryKind Kind,
    CategoryId? ParentId,
    bool IsEssential,
    bool AcceptsBenefit,
    bool IsSystem);
