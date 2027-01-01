namespace BeRich.Domain.Spending;

public enum CategoryKind
{
    Expense,
    Income,

    /// <summary>For system categories such as the opening balance (G5).</summary>
    Equity,
}
