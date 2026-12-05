using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The reference-data store lists the resorts one page at a time, by keyset on the code, offline
/// ones included (DESIGN §7; ADR 0012 §5). On SQLite.
/// </summary>
public sealed class ReferenceDataStoreResortTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Gateway = Id(5);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly WentOffline = new(2026, 10, 20);



    [Fact]
    public async Task ListResortsAsync_when_asked_for_the_first_page_gives_it_in_code_order_with_the_total()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListResortsAsync(find: null, Query(size: 2), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["RES1", "RES2"], page.Items.Select(resort => resort.Code));
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Equal(4, page.TotalCount);
        Assert.NotNull(page.NextCursor);
        Assert.Null(page.PreviousCursor);
    }



    [Fact]
    public async Task ListResortsAsync_when_a_resort_is_listed_gives_it_as_stored_with_its_gateway()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListResortsAsync(find: "RES1", Query(size: 2), withSearchCounts: false, CancellationToken.None);

        var resort = Assert.Single(page.Items);
        Assert.Equal(Id(11), resort.Id);
        Assert.Equal("RES1", resort.Code);
        Assert.Equal("Example Bay Resort", resort.Name);
        Assert.Equal("Bay", resort.ShortName);
        Assert.Equal(Brand.Sandals, resort.Brand);
        Assert.Equal("North Island", resort.Island);
        Assert.Equal("GGG", resort.GatewayAirportCode);
        Assert.Equal(25, resort.DriveMinutes);
        Assert.Null(resort.OfflineSince);
        Assert.Equal(Now, resort.FirstSeenUtc);
        Assert.Null(resort.SearchCount);
        Assert.Equal(1, resort.Version);
    }



    [Fact]
    public async Task ListResortsAsync_when_a_resort_is_offline_or_has_no_gateway_says_so()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListResortsAsync(find: null, Query(size: 10), withSearchCounts: false, CancellationToken.None);

        Assert.Equal([null, WentOffline, null, null], page.Items.Select(resort => resort.OfflineSince));
        Assert.Equal(["GGG", "GGG", null, "GGG"], page.Items.Select(resort => resort.GatewayAirportCode));
    }



    [Fact]
    public async Task ListResortsAsync_when_followed_by_its_cursors_walks_the_list_forwards_and_back()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new ReferenceDataStore(context);

        var first = await store.ListResortsAsync(find: null, Query(size: 3), withSearchCounts: false, CancellationToken.None);
        var second = await store.ListResortsAsync(find: null, Query(size: 3, after: first.NextCursor), withSearchCounts: false, CancellationToken.None);
        var back = await store.ListResortsAsync(find: null, Query(size: 3, before: second.PreviousCursor), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["RES4"], second.Items.Select(resort => resort.Code));
        Assert.Equal(3, second.FirstItemIndex);
        Assert.Null(second.NextCursor);
        Assert.Equal(["RES1", "RES2", "RES3"], back.Items.Select(resort => resort.Code));
        Assert.Equal(0, back.FirstItemIndex);
        Assert.Null(back.PreviousCursor);
    }



    [Fact]
    public async Task ListResortsAsync_when_sorted_descending_starts_from_the_last_code()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new ReferenceDataStore(context);

        var first = await store.ListResortsAsync(find: null, Query(size: 3, sort: "-code"), withSearchCounts: false, CancellationToken.None);
        var second = await store.ListResortsAsync(find: null, Query(size: 3, sort: "-code", after: first.NextCursor), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["RES4", "RES3", "RES2"], first.Items.Select(resort => resort.Code));
        Assert.Equal(["RES1"], second.Items.Select(resort => resort.Code));
    }



    [Theory]
    [InlineData("ES3", new[] { "RES3" })]
    [InlineData("Cove", new[] { "RES2" })]
    [InlineData(" Dune ", new[] { "RES3" })]
    [InlineData("es3", new[] { "RES3" })]
    [InlineData("COVE", new[] { "RES2" })]
    [InlineData("dune", new[] { "RES3" })]
    [InlineData("south", new[] { "RES3", "RES4" })]
    [InlineData("South", new[] { "RES3", "RES4" })]
    [InlineData("Nowhere", new string[0])]
    public async Task ListResortsAsync_when_text_is_given_lists_the_resorts_whose_code_names_or_island_hold_it(string find, string[] codes)
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListResortsAsync(find, Query(size: 10), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(codes, page.Items.Select(resort => resort.Code));
        Assert.Equal(codes.Length, page.TotalCount);
    }



    [Fact]
    public async Task ListResortsAsync_when_search_counts_are_asked_for_says_how_many_searches_include_each()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListResortsAsync(find: null, Query(size: 3), withSearchCounts: true, CancellationToken.None);

        Assert.Equal([2, 1, 0], page.Items.Select(resort => resort.SearchCount));
    }



    [Fact]
    public async Task ListResortsAsync_when_the_query_is_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "query",
            () => new ReferenceDataStore(context).ListResortsAsync(find: null, null!, withSearchCounts: false, CancellationToken.None)
        );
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

        Assert.True(PageQuery.TryResolve(request, ReferenceLists.ResortFields, ReferenceLists.ByCode, out var query));
        Assert.NotNull(query);

        return query;
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Id(100), "First"), Search(Id(101), "Second"));
        seed.Airports.Add
        (
            new Airport
            {
                Id = Gateway,
                Code = "GGG",
                Name = "Example International",
                City = "Example City",
                Country = "Exampleland",
                IsGateway = true,
                FirstSeenUtc = Now,
            }
        );

        // Stored out of order, so that the order comes from the query and not from the insert.
        seed.Resorts.AddRange
        (
            Resort(13, "RES3", "Example Dune Resort", shortName: "Dune", "South Island", gatewayId: null),
            Resort(11, "RES1", "Example Bay Resort", shortName: "Bay", "North Island", Gateway),
            Resort(14, "RES4", "Example Point Resort", shortName: null, "South Island", Gateway),
            Resort(12, "RES2", "Example Cove Resort", shortName: null, "North Island", Gateway)
        );
        seed.ResortSpans.AddRange
        (
            Span(20, 11, ResortSpan.OpenStart, ResortSpan.OpenEnd, ResortSpanStatus.Online),
            Span(21, 12, ResortSpan.OpenStart, WentOffline.AddDays(-1), ResortSpanStatus.Online),
            Span(22, 12, WentOffline, ResortSpan.OpenEnd, ResortSpanStatus.Offline),
            Span(23, 13, ResortSpan.OpenStart, new DateOnly(2026, 5, 31), ResortSpanStatus.Offline),
            Span(24, 13, new DateOnly(2026, 6, 1), ResortSpan.OpenEnd, ResortSpanStatus.Online),
            Span(25, 14, ResortSpan.OpenStart, ResortSpan.OpenEnd, ResortSpanStatus.Online)
        );
        seed.SearchResorts.AddRange
        (
            new SearchResort { Id = Id(200), SearchMatrixId = Id(100), ResortId = Id(11) },
            new SearchResort { Id = Id(201), SearchMatrixId = Id(101), ResortId = Id(11) },
            new SearchResort { Id = Id(202), SearchMatrixId = Id(100), ResortId = Id(12) }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Resort Resort
    (
        int id,
        string code,
        string name,
        string? shortName,
        string island,
        Guid? gatewayId
    )
    {
        return new Resort
        {
            Id = Id(id),
            Code = code,
            Name = name,
            ShortName = shortName,
            Brand = Brand.Sandals,
            Island = island,
            GatewayAirportId = gatewayId,
            DriveMinutes = id == 11 ? 25 : null,
            FirstSeenUtc = Now,
        };
    }



    private static ResortSpan Span
    (
        int id,
        int resortId,
        DateOnly from,
        DateOnly to,
        ResortSpanStatus status
    )
    {
        return new ResortSpan
        {
            Id = Id(id),
            ResortId = Id(resortId),
            EffDate = from,
            EndDate = to,
            Status = status,
        };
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
