using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

/// <summary>
/// Without flights, the values that matter only for flights are dropped (Barefoot#67).
/// </summary>
public sealed class FlightFieldsTests
{
    private static readonly SearchDefinition WithFlightValues = new()
    {
        Name = "Winter trip",
        Brand = Brand.Sandals,
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.OneTime,
        Cabin = Cabin.Business,
        DepartureAirportIds = [Guid.NewGuid()],
        MaxFlightMinutes = 480,
        MaxStopCount = 1,
        MaxDriveMinutes = 60,
    };



    [Fact]
    public void DropUnused_when_flights_are_off_drops_the_cabin_airports_longest_flight_and_most_stops()
    {
        var stored = FlightFields.DropUnused(WithFlightValues);

        Assert.Null(stored.Cabin);
        Assert.Empty(stored.DepartureAirportIds);
        Assert.Null(stored.MaxFlightMinutes);
        Assert.Null(stored.MaxStopCount);
        Assert.Equal(60, stored.MaxDriveMinutes);
        Assert.Equal("Winter trip", stored.Name);
    }



    [Fact]
    public void DropUnused_when_flights_are_on_keeps_the_definition_as_it_is()
    {
        var withFlights = WithFlightValues with { IncludeFlights = true };

        Assert.Same(withFlights, FlightFields.DropUnused(withFlights));
    }



    [Fact]
    public void DropUnused_when_the_definition_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("definition", () => FlightFields.DropUnused(null!));
    }
}
