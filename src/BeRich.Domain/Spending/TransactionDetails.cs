namespace BeRich.Domain.Spending;

/// <summary>What every transaction carries, whatever its kind.</summary>
public sealed record TransactionDetails(
    DateOnly OccurredOn,
    string Description,
    string? Notes,
    TransactionSource Source,
    DateTimeOffset CreatedAt);
