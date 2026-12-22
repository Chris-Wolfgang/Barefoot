using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The departure airports the editor offers as a person types (Barefoot#67).
/// </summary>
public sealed class AirportPickerOfferedTests
{
    [Fact]
    public void Offered_when_airports_are_loaded_are_the_departure_airports_by_code()
    {
        var airports = new[]
        {
            Airport("PHL", isDeparture: true),
            Airport("UVF", isDeparture: false),
            Airport("AVP", isDeparture: true),
            Airport("JFK", isDeparture: true),
        };

        Assert.Equal(["AVP", "JFK", "PHL"], AirportPicker.Offered(airports).Select(airport => airport.Code));
    }



    [Fact]
    public void Offered_when_no_airport_is_a_departure_airport_is_empty()
    {
        Assert.Empty(AirportPicker.Offered([Airport("UVF", isDeparture: false)]));
    }



    private static AirportResponse Airport(string code, bool isDeparture)
    {
        return new AirportResponse(Guid.NewGuid(), code, code + " International", "City of " + code, TimeZoneId: null, isDeparture, IsGateway: !isDeparture, DateTimeOffset.UnixEpoch, SearchCount: null, 1);
    }
}
