using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Users;

public sealed class ProfileEntryTests
{
    [Fact]
    public void Of_when_the_preferences_are_good_gives_them_with_the_zone_trimmed()
    {
        var profile = ProfileEntry.Of(new UpdateProfileRequest(" Europe/London ", 3, 2, 1));

        Assert.Equal(new UserProfile("Europe/London", 3, 2, 1), profile);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Of_when_no_zone_is_given_stores_none(string? timeZoneId)
    {
        var profile = ProfileEntry.Of(new UpdateProfileRequest(timeZoneId, 1));

        Assert.Equal(new UserProfile(TimeZoneId: null, 1, 0, 0), profile);
    }



    [Theory]
    [InlineData("Europe/Atlantis")]
    [InlineData("Eastern Standard Time")]
    [InlineData("soon")]
    public void Of_when_the_zone_is_not_an_IANA_zone_is_refused(string timeZoneId)
    {
        var thrown = Assert.Throws<ErrorCodeException>(() => ProfileEntry.Of(new UpdateProfileRequest(timeZoneId, 2)));

        Assert.Same(UserErrors.TimeZoneUnknown, thrown.Code);
        Assert.Equal($"'{timeZoneId}' is not a time zone the application knows.", thrown.Message);
    }



    [Fact]
    public void Of_when_the_zone_is_longer_than_is_stored_is_refused()
    {
        var tooLong = new string('a', ProfileEntry.MaxTimeZoneIdLength + 1);

        var thrown = Assert.Throws<ErrorCodeException>(() => ProfileEntry.Of(new UpdateProfileRequest(tooLong, 2)));

        Assert.Same(UserErrors.TimeZoneUnknown, thrown.Code);
        Assert.Equal(64, ProfileEntry.MaxTimeZoneIdLength);
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Of_when_there_is_no_adult_is_refused(int adults)
    {
        var thrown = Assert.Throws<ErrorCodeException>(() => ProfileEntry.Of(new UpdateProfileRequest("Europe/London", adults)));

        Assert.Same(UserErrors.AdultsNotPositive, thrown.Code);
    }



    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void Of_when_children_or_infants_are_below_zero_is_refused(int children, int infants)
    {
        var thrown = Assert.Throws<ErrorCodeException>(() => ProfileEntry.Of(new UpdateProfileRequest(TimeZoneId: null, 2, children, infants)));

        Assert.Same(UserErrors.YoungTravellersNegative, thrown.Code);
    }



    [Fact]
    public void Of_when_the_request_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("request", () => ProfileEntry.Of(null!));
    }
}
