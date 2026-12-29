using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Catalog;

public sealed class ReferenceErrorsTests
{
    [Fact]
    public void ShortNameRequired_when_read_is_a_422_warning()
    {
        Assert.Equal("resort.short_name_required", ReferenceErrors.ShortNameRequired.Name);
        Assert.Equal(422, ReferenceErrors.ShortNameRequired.Status);
        Assert.Equal(ErrorSeverity.Warning, ReferenceErrors.ShortNameRequired.Severity);
        Assert.Equal("Give the resort a short name.", ReferenceErrors.ShortNameRequired.Format());
    }



    [Fact]
    public void ShortNameTooLong_when_formatted_says_the_most_characters()
    {
        Assert.Equal("resort.short_name_too_long", ReferenceErrors.ShortNameTooLong.Name);
        Assert.Equal(422, ReferenceErrors.ShortNameTooLong.Status);
        Assert.Equal(ErrorSeverity.Warning, ReferenceErrors.ShortNameTooLong.Severity);
        Assert.Equal("A short name is at most 200 characters.", ReferenceErrors.ShortNameTooLong.Format(200));
    }



    [Fact]
    public void DriveMinutesNegative_when_read_is_a_422_warning()
    {
        Assert.Equal("resort.drive_minutes_negative", ReferenceErrors.DriveMinutesNegative.Name);
        Assert.Equal(422, ReferenceErrors.DriveMinutesNegative.Status);
        Assert.Equal(ErrorSeverity.Warning, ReferenceErrors.DriveMinutesNegative.Severity);
        Assert.Equal("The drive time cannot be less than zero minutes.", ReferenceErrors.DriveMinutesNegative.Format());
    }



    [Fact]
    public void TimeZoneRequired_when_read_is_a_422_warning()
    {
        Assert.Equal("airport.time_zone_required", ReferenceErrors.TimeZoneRequired.Name);
        Assert.Equal(422, ReferenceErrors.TimeZoneRequired.Status);
        Assert.Equal(ErrorSeverity.Warning, ReferenceErrors.TimeZoneRequired.Severity);
        Assert.Equal("Give the airport a time zone.", ReferenceErrors.TimeZoneRequired.Format());
    }



    [Fact]
    public void TimeZoneUnknown_when_formatted_quotes_what_was_given()
    {
        Assert.Equal("airport.time_zone_unknown", ReferenceErrors.TimeZoneUnknown.Name);
        Assert.Equal(422, ReferenceErrors.TimeZoneUnknown.Status);
        Assert.Equal(ErrorSeverity.Warning, ReferenceErrors.TimeZoneUnknown.Severity);
        Assert.Equal
        (
            "'Mars/Olympus' is not a time zone. Use an IANA name such as 'America/St_Vincent'.",
            ReferenceErrors.TimeZoneUnknown.Format("Mars/Olympus")
        );
    }
}
