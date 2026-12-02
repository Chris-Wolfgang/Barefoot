using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Concurrency;

public sealed class PreconditionTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("*")]
    [InlineData(" * ")]
    public void Check_when_no_version_is_named_asks_for_one(string? ifMatch)
    {
        Assert.Same(PreconditionErrors.Required, Precondition.Check(ifMatch, currentVersion: 3));
    }



    [Theory]
    [InlineData("\"2\"")]
    [InlineData("\"4\"")]
    [InlineData("W/\"3\"")]
    [InlineData("\"3\", \"4\"")]
    [InlineData("3")]
    [InlineData("\"three\"")]
    public void Check_when_the_tag_is_not_the_rows_version_says_the_row_changed(string ifMatch)
    {
        Assert.Same(PreconditionErrors.Failed, Precondition.Check(ifMatch, currentVersion: 3));
    }



    [Theory]
    [InlineData("\"3\"", 3)]
    [InlineData(" \"3\" ", 3)]
    [InlineData("\"0\"", 0)]
    public void Check_when_the_tag_is_the_rows_version_lets_the_change_go_ahead(string ifMatch, long currentVersion)
    {
        Assert.Null(Precondition.Check(ifMatch, currentVersion));
    }



    [Fact]
    public void Require_when_the_tag_is_the_rows_version_does_not_throw()
    {
        Assert.Null(Record.Exception(() => Precondition.Require("\"3\"", currentVersion: 3)));
    }



    [Fact]
    public void Require_when_the_change_is_refused_throws_with_the_code_that_says_why()
    {
        var missing = Assert.Throws<ErrorCodeException>(() => Precondition.Require(ifMatch: null, currentVersion: 3));
        var stale = Assert.Throws<ErrorCodeException>(() => Precondition.Require("\"2\"", currentVersion: 3));

        Assert.Same(PreconditionErrors.Required, missing.Code);
        Assert.Same(PreconditionErrors.Failed, stale.Code);
    }



    [Fact]
    public void Errors_when_read_are_a_428_and_a_412_the_caller_can_correct()
    {
        Assert.Equal("precondition.required", PreconditionErrors.Required.Name);
        Assert.Equal(428, PreconditionErrors.Required.Status);
        Assert.Equal(ErrorSeverity.Warning, PreconditionErrors.Required.Severity);
        Assert.Equal("precondition.failed", PreconditionErrors.Failed.Name);
        Assert.Equal(412, PreconditionErrors.Failed.Status);
        Assert.Equal(ErrorSeverity.Warning, PreconditionErrors.Failed.Severity);
        Assert.Equal("It was changed since you read it. Reload it and try again.", PreconditionErrors.Failed.Format());
    }
}
