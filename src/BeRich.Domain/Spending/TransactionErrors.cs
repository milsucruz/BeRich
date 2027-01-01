using BeRich.Domain.Common;

namespace BeRich.Domain.Spending;

public static class TransactionErrors
{
    public static readonly Error InvalidAmount = new("transaction.invalid_amount", "The amount must be greater than zero.");

    public static readonly Error SameAccount = new("transaction.same_account", "A transfer requires two different accounts.");
}
