using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class IfMatchTests
{
    [Theory]
    [InlineData("\"0\"", 0)]
    [InlineData("\"7\"", 7)]
    [InlineData(" \"42\" ", 42)]
    public void VersionOf_when_given_a_tag_returns_its_version(string ifMatch, long expected)
    {
        Assert.Equal(expected, IfMatch.VersionOf(ifMatch));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("*")]
    public void VersionOf_when_no_version_is_named_refuses_with_precondition_required(string? ifMatch)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => IfMatch.VersionOf(ifMatch));

        Assert.Same(PreconditionErrors.Required, refused.Code);
    }



    [Theory]
    [InlineData("7")]
    [InlineData("W/\"7\"")]
    [InlineData("\"7\", \"8\"")]
    [InlineData("\"seven\"")]
    public void VersionOf_when_the_value_is_not_a_tag_refuses_with_precondition_failed(string ifMatch)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => IfMatch.VersionOf(ifMatch));

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }
}
