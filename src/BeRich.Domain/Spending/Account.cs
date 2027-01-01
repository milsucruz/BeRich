namespace BeRich.Domain.Spending;

/// <summary>A place where money is. Its balance is the sum of its entries.</summary>
public sealed class Account
{
    public Account(string name, AccountType type, DateOnly openedOn, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(name);

        Id = AccountId.New();
        Name = name;
        Type = type;
        Currency = "BRL";
        OpenedOn = openedOn;
        CreatedAt = createdAt;
    }

    // For EF Core.
    private Account()
    {
        Name = null!;
        Currency = null!;
    }

    public AccountId Id { get; private set; }

    public string Name { get; private set; }

    public AccountType Type { get; private set; }

    public string Currency { get; private set; }

    public DateOnly OpenedOn { get; private set; }

    public bool IsEmergencyReserve { get; private set; }

    public bool IsSystem { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
