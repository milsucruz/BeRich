using System.Globalization;
using BeRich.Domain.Common;

namespace BeRich.UnitTests.Common;

public class MoneyTests
{
    // Spec 2.3
    [Theory]
    [InlineData("0")]
    [InlineData("0.01")]
    [InlineData("-350.5")]
    [InlineData("10.500")]
    [InlineData("99999999999999999.99")]
    [InlineData("-99999999999999999.99")]
    public void Create_keeps_a_valid_amount(string text)
    {
        decimal amount = decimal.Parse(text, CultureInfo.InvariantCulture);

        Result<Money> result = Money.Create(amount);

        Assert.True(result.IsSuccess);
        Assert.Equal(amount, result.Value.Amount);
    }

    // Spec 2.3: rejected, never rounded
    [Theory]
    [InlineData("0.001")]
    [InlineData("10.555")]
    [InlineData("-1.999")]
    public void Create_rejects_more_than_two_decimal_places(string text)
    {
        Result<Money> result = Money.Create(decimal.Parse(text, CultureInfo.InvariantCulture));

        Assert.Equal("money.too_many_decimals", result.Error?.Code);
    }

    // Spec 2.3: numeric(19,2)
    [Theory]
    [InlineData("100000000000000000")]
    [InlineData("-100000000000000000")]
    public void Create_rejects_an_amount_that_does_not_fit_the_database(string text)
    {
        Result<Money> result = Money.Create(decimal.Parse(text, CultureInfo.InvariantCulture));

        Assert.Equal("money.out_of_range", result.Error?.Code);
    }

    [Fact]
    public void Negate_inverts_the_sign()
    {
        Money money = Money.Create(12.34m).Value;

        Assert.Equal(-12.34m, money.Negate().Amount);
    }
}
