using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Validation;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Keys;

public sealed class ErrorCodeExceptionTests
{
    private static readonly ErrorCode Limit = new("sample.limit_reached", 422, "At most {0} of {1}.");

    private static readonly ErrorCode Plain = new("sample.plain", 409, "Nothing to fill in.");



    [Fact]
    public void Constructor_when_given_a_code_and_its_values_carries_the_code_and_the_filled_message()
    {
        var thrown = new ErrorCodeException(Limit, 3, "searches");

        Assert.Same(Limit, thrown.Code);
        Assert.Equal("At most 3 of searches.", thrown.Message);
    }



    [Fact]
    public void Constructor_when_the_code_takes_no_values_carries_its_message()
    {
        var thrown = new ErrorCodeException(Plain);

        Assert.Same(Plain, thrown.Code);
        Assert.Equal("Nothing to fill in.", thrown.Message);
    }



    [Fact]
    public void Constructor_when_given_no_code_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => new ErrorCodeException(null!));

        Assert.Equal("code", thrown.ParamName);
    }



    [Fact]
    public void Constructor_when_given_too_few_values_throws()
    {
        Assert.Throws<ArgumentException>(() => new ErrorCodeException(Limit, 3));
    }



    [Fact]
    public void Of_when_given_a_failure_carries_its_code_and_its_message()
    {
        var failure = ValidationFailure.Of(Limit, "Count", 5, "recipients");

        var thrown = ErrorCodeException.Of(failure);

        Assert.Same(Limit, thrown.Code);
        Assert.Equal("At most 5 of recipients.", thrown.Message);
    }



    [Fact]
    public void Of_when_given_no_failure_throws()
    {
        Assert.Throws<ArgumentNullException>("failure", () => ErrorCodeException.Of(null!));
    }
}
