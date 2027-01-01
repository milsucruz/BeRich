namespace BeRich.Domain.Common;

/// <summary>An amount in BRL, with up to two decimal places. It may be negative or zero.</summary>
public readonly record struct Money
{
    // The largest value of numeric(19,2).
    private const decimal _limit = 99_999_999_999_999_999.99m;

    private Money(decimal amount)
    {
        Amount = amount;
    }

    public decimal Amount { get; }

    /// <summary>Rejects what does not fit instead of rounding it.</summary>
    public static Result<Money> Create(decimal amount)
    {
        if (decimal.Round(amount, 2) != amount)
        {
            return Result.Failure<Money>(MoneyErrors.TooManyDecimals);
        }

        return Math.Abs(amount) > _limit
            ? Result.Failure<Money>(MoneyErrors.OutOfRange)
            : Result.Success(new Money(amount));
    }

    public Money Negate() => new(-Amount);
}
