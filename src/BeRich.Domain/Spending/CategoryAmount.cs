using BeRich.Domain.Common;

namespace BeRich.Domain.Spending;

/// <summary>One line of an expense, income or refund. The amount is informed as a positive value.</summary>
public sealed record CategoryAmount(CategoryId CategoryId, Money Amount);
