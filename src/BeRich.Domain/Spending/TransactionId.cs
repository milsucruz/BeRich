namespace BeRich.Domain.Spending;

public readonly record struct TransactionId(Guid Value)
{
    public static TransactionId New() => new(Guid.CreateVersion7());
}
