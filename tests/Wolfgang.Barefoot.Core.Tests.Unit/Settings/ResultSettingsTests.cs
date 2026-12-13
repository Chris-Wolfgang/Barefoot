using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Settings;

public sealed class ResultSettingsTests
{
    [Fact]
    public void FlightOptionsPageSize_when_read_is_ten_and_refuses_less_than_one_or_more_than_fifty()
    {
        Assert.Equal("results.flight_options_page_size", ResultSettings.FlightOptionsPageSize.Name);
        Assert.Equal(10, ResultSettings.FlightOptionsPageSize.Default);
        Assert.False(ResultSettings.FlightOptionsPageSize.RequiresRestart);
        Assert.Equal("How many round trips one page of a departure airport's flight options holds.", ResultSettings.FlightOptionsPageSize.Description);
        Assert.Null(ResultSettings.FlightOptionsPageSize.Validate(1));
        Assert.Null(ResultSettings.FlightOptionsPageSize.Validate(50));
        Assert.Equal("A page of flight options holds between 1 and 50 round trips.", ResultSettings.FlightOptionsPageSize.Validate(0));
        Assert.Equal("A page of flight options holds between 1 and 50 round trips.", ResultSettings.FlightOptionsPageSize.Validate(51));
    }
}
