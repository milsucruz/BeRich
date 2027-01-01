using BeRich.Domain.Common;
using BeRich.Domain.Spending;

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BeRich.Infrastructure.Spending.Persistence;

/// <summary>
/// How the ledger types are stored. The text of each enum is spelled out, so renaming a C# member
/// never changes what is in the database.
/// </summary>
internal static class SpendingConverters
{
    public static readonly ValueConverter<Money, decimal> Money =
        new(money => money.Amount, amount => Domain.Common.Money.Create(amount).Value);

    public static readonly ValueConverter<AccountId, Guid> AccountId =
        new(id => id.Value, value => new AccountId(value));

    public static readonly ValueConverter<CategoryId, Guid> CategoryId =
        new(id => id.Value, value => new CategoryId(value));

    public static readonly ValueConverter<TransactionId, Guid> TransactionId =
        new(id => id.Value, value => new TransactionId(value));

    public static readonly ValueConverter<AccountType, string> AccountType = Text(new Dictionary<AccountType, string>
    {
        [Domain.Spending.AccountType.Checking] = "checking",
        [Domain.Spending.AccountType.Savings] = "savings",
        [Domain.Spending.AccountType.Cash] = "cash",
        [Domain.Spending.AccountType.Benefit] = "benefit",
    });

    public static readonly ValueConverter<CategoryKind, string> CategoryKind = Text(new Dictionary<CategoryKind, string>
    {
        [Domain.Spending.CategoryKind.Expense] = "expense",
        [Domain.Spending.CategoryKind.Income] = "income",
        [Domain.Spending.CategoryKind.Equity] = "equity",
    });

    public static readonly ValueConverter<TransactionKind, string> TransactionKind = Text(new Dictionary<TransactionKind, string>
    {
        [Domain.Spending.TransactionKind.Expense] = "expense",
        [Domain.Spending.TransactionKind.Income] = "income",
        [Domain.Spending.TransactionKind.Refund] = "refund",
        [Domain.Spending.TransactionKind.Transfer] = "transfer",
        [Domain.Spending.TransactionKind.Opening] = "opening",
    });

    public static readonly ValueConverter<TransactionSource, string> TransactionSource = Text(new Dictionary<TransactionSource, string>
    {
        [Domain.Spending.TransactionSource.Manual] = "manual",
        [Domain.Spending.TransactionSource.Import] = "import",
        [Domain.Spending.TransactionSource.Recurrence] = "recurrence",
        [Domain.Spending.TransactionSource.Investments] = "investments",
        [Domain.Spending.TransactionSource.Lending] = "lending",
    });

    private static ValueConverter<TEnum, string> Text<TEnum>(Dictionary<TEnum, string> texts)
        where TEnum : struct, Enum
    {
        Dictionary<string, TEnum> values = texts.ToDictionary(pair => pair.Value, pair => pair.Key);

        return new ValueConverter<TEnum, string>(value => texts[value], text => values[text]);
    }
}
