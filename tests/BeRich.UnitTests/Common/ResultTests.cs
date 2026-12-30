using BeRich.Domain.Common;

namespace BeRich.UnitTests.Common;

public class ResultTests
{
    private static readonly Error _error = new("test.failed", "Something expected went wrong.");

    [Fact]
    public void Success_exposes_the_value()
    {
        Result<int> result = Result.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Failure_exposes_the_error()
    {
        Result result = Result.Failure(_error);

        Assert.False(result.IsSuccess);
        Assert.Equal(_error, result.Error);
    }

    [Fact]
    public void Reading_the_value_of_a_failure_throws()
    {
        Result<int> result = Result.Failure<int>(_error);

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }
}
