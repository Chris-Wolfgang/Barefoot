using Microsoft.Playwright;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Lookups;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// The kind of trouble a lookup that threw met, which a tripped run is aborted with.
/// </summary>
public sealed class FailureKindsTests
{
    [Fact]
    public void Of_when_given_each_failure_names_its_kind()
    {
        Assert.Equal(AbortKind.SiteBlocked, FailureKinds.Of(new BookingSiteException(AbortKind.SiteBlocked, "refused")));
        Assert.Equal(AbortKind.SiteNotResponding, FailureKinds.Of(new TimeoutException()));
        Assert.Equal(AbortKind.SiteNotResponding, FailureKinds.Of(new PlaywrightException("closed")));
        Assert.Null(FailureKinds.Of(new InvalidOperationException()));
    }



    [Fact]
    public void Of_when_given_no_exception_throws()
    {
        Assert.Throws<ArgumentNullException>("exception", () => FailureKinds.Of(null!));
    }
}
