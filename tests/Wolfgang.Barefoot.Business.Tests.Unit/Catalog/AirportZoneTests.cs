using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// An airport's time zone is the IANA name of a zone the application knows (DESIGN §7).
/// </summary>
public sealed class AirportZoneTests
{
    [Theory]
    [InlineData("America/St_Vincent")]
    [InlineData("America/New_York")]
    [InlineData("  America/Jamaica ")]
    public void Of_when_the_zone_is_an_IANA_name_is_the_name_trimmed(string entered)
    {
        Assert.Equal(entered.Trim(), AirportZone.Of(new SetAirportTimeZoneRequest(entered)));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Of_when_the_zone_is_empty_refuses_it(string? entered)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => AirportZone.Of(new SetAirportTimeZoneRequest(entered!)));

        Assert.Same(ReferenceErrors.TimeZoneRequired, refused.Code);
    }



    [Theory]
    [InlineData("Mars/Olympus")]
    [InlineData("Eastern Standard Time")]
    [InlineData("-05:00")]
    public void Of_when_the_zone_is_not_an_IANA_name_refuses_it_and_quotes_it(string entered)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => AirportZone.Of(new SetAirportTimeZoneRequest(entered)));

        Assert.Same(ReferenceErrors.TimeZoneUnknown, refused.Code);
        Assert.Contains(entered, refused.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Of_when_the_request_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("request", () => AirportZone.Of(null!));
    }
}
