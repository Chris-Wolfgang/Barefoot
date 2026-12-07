using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// A resort's short name and drive time are checked before they are stored (DESIGN §7).
/// </summary>
public sealed class ResortEntryTests
{
    [Fact]
    public void Of_when_the_values_are_good_trims_the_short_name()
    {
        var edit = ResortEntry.Of(new UpdateResortRequest("  Grande Example ", 45));

        Assert.Equal(new ResortEdit("Grande Example", 45), edit);
    }



    [Fact]
    public void Of_when_the_drive_time_is_zero_accepts_it()
    {
        Assert.Equal(0, ResortEntry.Of(new UpdateResortRequest("Grande Example", 0)).DriveMinutes);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Of_when_the_short_name_is_empty_refuses_it(string? shortName)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => ResortEntry.Of(new UpdateResortRequest(shortName!, 45)));

        Assert.Same(ReferenceErrors.ShortNameRequired, refused.Code);
    }



    [Fact]
    public void Of_when_the_short_name_is_longer_than_is_stored_refuses_it_and_accepts_the_longest()
    {
        var longest = new string('a', ResortEntry.MaxShortNameLength);

        var refused = Assert.Throws<ErrorCodeException>(() => ResortEntry.Of(new UpdateResortRequest(longest + "a", 45)));

        Assert.Equal(200, longest.Length);
        Assert.Equal(longest, ResortEntry.Of(new UpdateResortRequest(" " + longest + " ", 45)).ShortName);
        Assert.Same(ReferenceErrors.ShortNameTooLong, refused.Code);
        Assert.Contains("200", refused.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Of_when_the_drive_time_is_negative_refuses_it()
    {
        var refused = Assert.Throws<ErrorCodeException>(() => ResortEntry.Of(new UpdateResortRequest("Grande Example", -1)));

        Assert.Same(ReferenceErrors.DriveMinutesNegative, refused.Code);
    }



    [Fact]
    public void Of_when_both_values_are_wrong_reports_the_short_name()
    {
        var refused = Assert.Throws<ErrorCodeException>(() => ResortEntry.Of(new UpdateResortRequest("", -1)));

        Assert.Same(ReferenceErrors.ShortNameRequired, refused.Code);
    }



    [Fact]
    public void Of_when_the_request_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("request", () => ResortEntry.Of(null!));
    }
}
