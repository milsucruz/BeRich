namespace BeRich.Domain.Common;

public static class MoneyErrors
{
    public static readonly Error TooManyDecimals = new("money.too_many_decimals", "An amount has at most two decimal places.");

    public static readonly Error OutOfRange = new("money.out_of_range", "The amount is too large.");
}
