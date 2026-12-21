using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>
/// What the tests of the search editor work with: three resorts, three departure airports and a search.
/// </summary>
internal static class EditorData
{
    /// <summary>The resorts, on two islands and of both brands.</summary>
    public static readonly IReadOnlyList<ResortResponse> Resorts =
    [
        Resort("SGL", "Sandals Regency La Toc", "St. Lucia", "UVF", Brand.Sandals),
        Resort("SMB", "Sandals Montego Bay", "Jamaica", "MBJ", Brand.Sandals),
        Resort("BNG", "Beaches Negril", "Jamaica", "MBJ", Brand.Beaches),
    ];

    /// <summary>The departure airports.</summary>
    public static readonly IReadOnlyList<AirportResponse> Airports =
    [
        Airport("JFK", "John F. Kennedy International", "New York"),
        Airport("LGA", "LaGuardia", "New York"),
        Airport("PHL", "Philadelphia International", "Philadelphia"),
    ];

    /// <summary>A complete search with every value the editor has no field for.</summary>
    public static readonly SearchDefinition Stored = new()
    {
        Name = "Spring",
        Brand = Brand.Sandals,
        ResortIds = [Resorts[0].Id],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.Recurring,
        RecurringFirstMonth = 2,
        RecurringFirstDay = 15,
        RecurringLastMonth = 3,
        RecurringLastDay = 15,
        IncludeFlights = true,
        Cabin = Cabin.Economy,
        DepartureAirportIds = [Airports[2].Id],
        RoomLevelIds = [Guid.NewGuid()],
        RoomViewIds = [Guid.NewGuid()],
        RoomTypeIds = [Guid.NewGuid()],
        MustHaveFeatureIds = [Guid.NewGuid()],
        MaxTotalAmount = 9000,
        MaxDriveMinutes = 90,
        MaxFlightMinutes = 600,
        MaxStopCount = 1,
        RecipientIds = [Guid.NewGuid()],
        RunOrder = 75,
    };




    private static ResortResponse Resort(string code, string name, string island, string gateway, Brand brand)
    {
        return new ResortResponse(Guid.NewGuid(), code, name, ShortName: null, brand, island, gateway, DriveMinutes: 90, OfflineSince: null, DateTimeOffset.UnixEpoch, SearchCount: null, 1);
    }



    private static AirportResponse Airport(string code, string name, string city)
    {
        return new AirportResponse(Guid.NewGuid(), code, name, city, TimeZoneId: null, IsDeparture: true, IsGateway: false, DateTimeOffset.UnixEpoch, SearchCount: null, 1);
    }
}
