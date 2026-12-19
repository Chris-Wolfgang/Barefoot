using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The reference-data store finds an airport by its city as well as by its code and name, so the
/// Editor can pick a departure airport by city (Barefoot#67). On SQLite.
/// </summary>
public sealed class ReferenceDataStoreAirportCityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Theory]
    [InlineData("Kingston", new[] { "KIN" })]
    [InlineData("kingston", new[] { "KIN" })]
    [InlineData(" INGST ", new[] { "KIN" })]
    [InlineData("vieux", new[] { "UVF" })]
    [InlineData("Bay", new[] { "MBJ" })]
    [InlineData("Castries", new string[0])]
    public async Task ListAirportsAsync_when_text_is_in_the_city_lists_the_airports_of_that_city(string find, string[] codes)
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListAirportsAsync(find, Query(size: 10), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(codes, page.Items.Select(airport => airport.Code));
        Assert.Equal(codes.Length, page.TotalCount);
    }



    [Fact]
    public async Task ListAirportsAsync_when_an_airport_is_listed_gives_its_city()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListAirportsAsync(find: null, Query(size: 10), withSearchCounts: false, CancellationToken.None);

        Assert.Equal
        (
            ["Kingston", "Montego Bay", "Vieux Fort"],
            page.Items.Select(airport => airport.City)
        );
    }



    private static PageQuery Query(int size)
    {
        var request = new PageRequest(Size: size);

        Assert.True(PageQuery.TryResolve(request, ReferenceLists.AirportFields, ReferenceLists.ByCode, out var query));

        return query;
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Airports.AddRange
        (
            Airport(1, "KIN", "Norman Manley International", "Kingston"),
            Airport(2, "MBJ", "Sangster International", "Montego Bay"),
            Airport(3, "UVF", "Hewanorra International", "Vieux Fort")
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Airport Airport(int number, string code, string name, string city)
    {
        return new Airport
        {
            Id = new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            Code = code,
            Name = name,
            City = city,
            Country = "Exampleland",
            IsDeparture = true,
            FirstSeenUtc = Now,
        };
    }
}
