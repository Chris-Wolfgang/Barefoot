using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory reference-data store finds an airport by its city, as the database store does
/// (Barefoot#67).
/// </summary>
public sealed class InMemoryReferenceDataStoreAirportCityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryReferenceDataStore _store = new();



    public InMemoryReferenceDataStoreAirportCityTests()
    {
        _store.Hold(Airport(1, "KIN", "Norman Manley International", "Kingston"));
        _store.Hold(Airport(2, "MBJ", "Sangster International", "Montego Bay"));
    }



    [Theory]
    [InlineData("Kingston", "KIN")]
    [InlineData(" montego ", "MBJ")]
    public async Task ListAirportsAsync_when_text_is_in_the_city_lists_the_airport_of_that_city(string find, string code)
    {
        var page = await _store.ListAirportsAsync(find, Query(), withSearchCounts: false, CancellationToken.None);

        var airport = Assert.Single(page.Items);
        Assert.Equal(code, airport.Code);
    }



    private static PageQuery Query()
    {
        var request = new PageRequest(Size: 5);

        Assert.True(PageQuery.TryResolve(request, ReferenceLists.AirportFields, ReferenceLists.ByCode, out var query));

        return query;
    }



    private static AirportResponse Airport(int id, string code, string name, string city)
    {
        return new AirportResponse
        (
            new Guid(id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            code,
            name,
            city,
            TimeZoneId: null,
            IsDeparture: true,
            IsGateway: false,
            Now,
            SearchCount: null,
            Version: 1
        );
    }
}
