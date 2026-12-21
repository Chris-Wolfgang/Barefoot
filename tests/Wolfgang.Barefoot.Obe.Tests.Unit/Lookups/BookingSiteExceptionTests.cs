using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Lookups;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

public sealed class BookingSiteExceptionTests
{
    [Fact]
    public void BookingSiteException_when_made_without_a_kind_is_a_changed_page()
    {
        var inner = new InvalidOperationException("inner");

        Assert.Equal(AbortKind.SiteChanged, new BookingSiteException().Kind);
        Assert.Equal("The booking site's page has changed.", new BookingSiteException().Message);
        Assert.Equal(AbortKind.SiteChanged, new BookingSiteException("changed").Kind);
        Assert.Equal("changed", new BookingSiteException("changed").Message);
        Assert.Equal(AbortKind.SiteChanged, new BookingSiteException("changed", inner).Kind);
        Assert.Same(inner, new BookingSiteException("changed", inner).InnerException);
    }



    [Fact]
    public void BookingSiteException_when_made_with_a_kind_keeps_it()
    {
        var thrown = new BookingSiteException(AbortKind.SiteBlocked, "refused");

        Assert.Equal(AbortKind.SiteBlocked, thrown.Kind);
        Assert.Equal("refused", thrown.Message);
    }
}
