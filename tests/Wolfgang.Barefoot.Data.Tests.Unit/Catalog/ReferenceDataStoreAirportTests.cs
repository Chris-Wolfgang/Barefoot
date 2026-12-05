using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The reference-data store lists the airports one page at a time, by keyset on the code
/// (DESIGN §7; ADR 0012 §5). On SQLite.
/// </summary>
public sealed class ReferenceDataStoreAirportTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly string[] Codes = ["AAA", "BBB", "CCC", "DDD", "EEE"];



    [Fact]
    public async Task ListAirportsAsync_when_asked_for_the_first_page_gives_it_in_code_order_with_the_total()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListAirportsAsync(find: null, Query(size: 2), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["AAA", "BBB"], page.Items.Select(airport => airport.Code));
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Equal(5, page.TotalCount);
        Assert.NotNull(page.NextCursor);
        Assert.Null(page.PreviousCursor);
    }



    [Fact]
    public async Task ListAirportsAsync_when_an_airport_is_listed_gives_it_as_stored()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListAirportsAsync(find: "BBB", Query(size: 2), withSearchCounts: false, CancellationToken.None);

        var airport = Assert.Single(page.Items);
        Assert.Equal(Id(11), airport.Id);
        Assert.Equal("BBB", airport.Code);
        Assert.Equal("Field BBB", airport.Name);
        Assert.Equal("America/New_York", airport.TimeZoneId);
        Assert.True(airport.IsDeparture);
        Assert.False(airport.IsGateway);
        Assert.Equal(Now, airport.FirstSeenUtc);
        Assert.Null(airport.SearchCount);
        Assert.Equal(1, airport.Version);
    }



    [Fact]
    public async Task ListAirportsAsync_when_followed_by_its_cursors_walks_the_list_forwards_and_back()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new ReferenceDataStore(context);

        var first = await store.ListAirportsAsync(find: null, Query(size: 2), withSearchCounts: false, CancellationToken.None);
        var second = await store.ListAirportsAsync(find: null, Query(size: 2, after: first.NextCursor), withSearchCounts: false, CancellationToken.None);
        var third = await store.ListAirportsAsync(find: null, Query(size: 2, after: second.NextCursor), withSearchCounts: false, CancellationToken.None);
        var back = await store.ListAirportsAsync(find: null, Query(size: 2, before: third.PreviousCursor), withSearchCounts: false, CancellationToken.None);
        var start = await store.ListAirportsAsync(find: null, Query(size: 2, before: back.PreviousCursor), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["CCC", "DDD"], second.Items.Select(airport => airport.Code));
        Assert.Equal(2, second.FirstItemIndex);
        Assert.Equal(5, second.TotalCount);
        Assert.Equal(["EEE"], third.Items.Select(airport => airport.Code));
        Assert.Equal(4, third.FirstItemIndex);
        Assert.Null(third.NextCursor);
        Assert.Equal(["CCC", "DDD"], back.Items.Select(airport => airport.Code));
        Assert.Equal(2, back.FirstItemIndex);
        Assert.Equal(["AAA", "BBB"], start.Items.Select(airport => airport.Code));
        Assert.Equal(0, start.FirstItemIndex);
        Assert.Null(start.PreviousCursor);
    }



    [Fact]
    public async Task ListAirportsAsync_when_sorted_descending_walks_from_the_last_code_to_the_first()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new ReferenceDataStore(context);

        var first = await store.ListAirportsAsync(find: null, Query(size: 2, sort: "-code"), withSearchCounts: false, CancellationToken.None);
        var second = await store.ListAirportsAsync(find: null, Query(size: 2, sort: "-code", after: first.NextCursor), withSearchCounts: false, CancellationToken.None);
        var back = await store.ListAirportsAsync(find: null, Query(size: 2, sort: "-code", before: second.PreviousCursor), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["EEE", "DDD"], first.Items.Select(airport => airport.Code));
        Assert.Equal(["CCC", "BBB"], second.Items.Select(airport => airport.Code));
        Assert.Equal(["EEE", "DDD"], back.Items.Select(airport => airport.Code));
    }



    [Theory]
    [InlineData("Field C", new[] { "CCC" })]
    [InlineData("  DD ", new[] { "DDD" })]
    [InlineData("dd", new[] { "DDD" })]
    [InlineData("fIELD c", new[] { "CCC" })]
    [InlineData("Field", new[] { "AAA", "BBB", "CCC", "DDD", "EEE" })]
    [InlineData("Nowhere", new string[0])]
    public async Task ListAirportsAsync_when_text_is_given_lists_the_airports_whose_code_or_name_holds_it(string find, string[] codes)
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListAirportsAsync(find, Query(size: 10), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(codes, page.Items.Select(airport => airport.Code));
        Assert.Equal(codes.Length, page.TotalCount);
    }



    [Fact]
    public async Task ListAirportsAsync_when_search_counts_are_asked_for_says_how_many_searches_depart_from_each()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListAirportsAsync(find: null, Query(size: 3), withSearchCounts: true, CancellationToken.None);

        Assert.Equal([2, 1, 0], page.Items.Select(airport => airport.SearchCount));
    }



    [Fact]
    public async Task ListAirportsAsync_when_the_query_is_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "query",
            () => new ReferenceDataStore(context).ListAirportsAsync(find: null, null!, withSearchCounts: false, CancellationToken.None)
        );
        Assert.Throws<ArgumentNullException>("context", () => new ReferenceDataStore(null!));
    }



    private static PageQuery Query
    (
        int size,
        string? sort = null,
        string? after = null,
        string? before = null
    )
    {
        var request = new PageRequest(after, before, sort, size);

        Assert.True(PageQuery.TryResolve(request, ReferenceLists.AirportFields, ReferenceLists.ByCode, out var query));

        return query;
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Id(100), "First"), Search(Id(101), "Second"));

        // Stored out of order, so that the order comes from the query and not from the insert.
        foreach (var index in new[] { 3, 0, 4, 1, 2 })
        {
            seed.Airports.Add
            (
                new Airport
                {
                    Id = Id(10 + index),
                    Code = Codes[index],
                    Name = "Field " + Codes[index],
                    City = "Example City",
                    Country = "Exampleland",
                    TimeZoneId = index == 1 ? "America/New_York" : null,
                    IsDeparture = true,
                    FirstSeenUtc = Now,
                }
            );
        }

        seed.SearchDepartureAirports.AddRange
        (
            new SearchDepartureAirport { Id = Id(200), SearchMatrixId = Id(100), AirportId = Id(10) },
            new SearchDepartureAirport { Id = Id(201), SearchMatrixId = Id(101), AirportId = Id(10) },
            new SearchDepartureAirport { Id = Id(202), SearchMatrixId = Id(100), AirportId = Id(11) }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search(Guid id, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
