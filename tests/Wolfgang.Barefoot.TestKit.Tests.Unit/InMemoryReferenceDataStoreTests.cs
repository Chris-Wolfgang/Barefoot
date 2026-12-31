using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryReferenceDataStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryReferenceDataStore _store = new();



    public InMemoryReferenceDataStoreTests()
    {
        _store.Hold(Airport(3, "CCC", "Field Three", searchCount: null));
        _store.Hold(Airport(1, "AAA", "Field One", searchCount: 4));
        _store.Hold(Airport(2, "BBB", "Field Two", searchCount: null));
        _store.Hold(Resort(2, "RES2", "Example Cove Resort", shortName: null, "North Island", searchCount: 2));
        _store.Hold(Resort(1, "RES1", "Example Bay Resort", shortName: "Bay", "South Island", searchCount: null));
    }



    [Fact]
    public async Task ListAirportsAsync_when_followed_by_its_cursors_walks_the_list_in_code_order_and_back()
    {
        var first = await _store.ListAirportsAsync(find: null, Query(size: 2), withSearchCounts: false, CancellationToken.None);
        var second = await _store.ListAirportsAsync(find: null, Query(size: 2, after: first.NextCursor), withSearchCounts: false, CancellationToken.None);
        var back = await _store.ListAirportsAsync(find: null, Query(size: 2, before: second.PreviousCursor), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["AAA", "BBB"], first.Items.Select(airport => airport.Code));
        Assert.Equal(3, first.TotalCount);
        Assert.Equal(["CCC"], second.Items.Select(airport => airport.Code));
        Assert.Equal(2, second.FirstItemIndex);
        Assert.Null(second.NextCursor);
        Assert.Equal(["AAA", "BBB"], back.Items.Select(airport => airport.Code));
        Assert.Null(back.PreviousCursor);
    }



    [Fact]
    public async Task ListAirportsAsync_when_sorted_descending_walks_from_the_last_code()
    {
        var first = await _store.ListAirportsAsync(find: null, Query(size: 2, sort: "-code"), withSearchCounts: false, CancellationToken.None);
        var second = await _store.ListAirportsAsync(find: null, Query(size: 2, sort: "-code", after: first.NextCursor), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(["CCC", "BBB"], first.Items.Select(airport => airport.Code));
        Assert.Equal(["AAA"], second.Items.Select(airport => airport.Code));
    }



    [Fact]
    public async Task ListAirportsAsync_when_text_is_given_lists_the_airports_whose_code_or_name_holds_it()
    {
        var byName = await _store.ListAirportsAsync(find: " Two ", Query(size: 5), withSearchCounts: false, CancellationToken.None);
        var byCode = await _store.ListAirportsAsync(find: "AA", Query(size: 5), withSearchCounts: false, CancellationToken.None);

        Assert.Equal("BBB", Assert.Single(byName.Items).Code);
        Assert.Equal(1, byName.TotalCount);
        Assert.Equal("AAA", Assert.Single(byCode.Items).Code);
    }



    [Fact]
    public async Task ListAirportsAsync_when_counts_are_asked_for_gives_them_and_leaves_them_out_otherwise()
    {
        var with = await _store.ListAirportsAsync(find: null, Query(size: 5), withSearchCounts: true, CancellationToken.None);
        var without = await _store.ListAirportsAsync(find: null, Query(size: 5), withSearchCounts: false, CancellationToken.None);

        Assert.Equal([4, 0, 0], with.Items.Select(airport => airport.SearchCount));
        Assert.All(without.Items, airport => Assert.Null(airport.SearchCount));
    }



    [Fact]
    public async Task ListResortsAsync_when_listed_gives_the_resorts_in_code_order_with_counts_only_when_asked()
    {
        var with = await _store.ListResortsAsync(find: null, ResortQuery(size: 1), withSearchCounts: true, CancellationToken.None);
        var next = await _store.ListResortsAsync(find: null, ResortQuery(size: 1, after: with.NextCursor), withSearchCounts: false, CancellationToken.None);

        Assert.Equal("RES1", Assert.Single(with.Items).Code);
        Assert.Equal(0, with.Items[0].SearchCount);
        Assert.Equal(2, with.TotalCount);
        Assert.Equal("RES2", Assert.Single(next.Items).Code);
        Assert.Null(next.Items[0].SearchCount);
    }



    [Theory]
    [InlineData("Cove", "RES2")]
    [InlineData("Bay", "RES1")]
    [InlineData("South", "RES1")]
    [InlineData("ES2", "RES2")]
    [InlineData("es2", "RES2")]
    [InlineData("cOVE", "RES2")]
    public async Task ListResortsAsync_when_text_is_given_lists_the_resorts_whose_code_names_or_island_hold_it(string find, string code)
    {
        var page = await _store.ListResortsAsync(find, ResortQuery(size: 5), withSearchCounts: false, CancellationToken.None);

        Assert.Equal(code, Assert.Single(page.Items).Code);
    }



    [Fact]
    public async Task ReadLastRefreshAsync_when_a_time_is_set_gives_it_and_nothing_otherwise()
    {
        Assert.Null(await _store.ReadLastRefreshAsync(CancellationToken.None));

        _store.LastRefresh = Now;

        Assert.Equal(Now, await _store.ReadLastRefreshAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ListAirportsAsync_when_an_argument_is_missing_or_a_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        Assert.Throws<ArgumentNullException>("airport", () => _store.Hold((AirportResponse)null!));
        Assert.Throws<ArgumentNullException>("resort", () => _store.Hold((ResortResponse)null!));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => _store.ListAirportsAsync(find: null, null!, withSearchCounts: false, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => _store.ListResortsAsync(find: null, null!, withSearchCounts: false, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListAirportsAsync(find: null, Query(size: 2), withSearchCounts: false, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListResortsAsync(find: null, ResortQuery(size: 2), withSearchCounts: false, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadLastRefreshAsync(cancelled.Token));
    }



    private static PageQuery Query
    (
        int size,
        string? sort = null,
        string? after = null,
        string? before = null
    )
    {
        return Resolve(ReferenceLists.AirportFields, size, sort, after, before);
    }



    private static PageQuery ResortQuery
    (
        int size,
        string? sort = null,
        string? after = null,
        string? before = null
    )
    {
        return Resolve(ReferenceLists.ResortFields, size, sort, after, before);
    }



    private static PageQuery Resolve
    (
        IReadOnlyList<string> fields,
        int size,
        string? sort,
        string? after,
        string? before
    )
    {
        var request = new PageRequest(after, before, sort, size);

        Assert.True(PageQuery.TryResolve(request, fields, ReferenceLists.ByCode, out var query));
        Assert.NotNull(query);

        return query;
    }



    private static AirportResponse Airport
    (
        int id,
        string code,
        string name,
        int? searchCount
    )
    {
        return new AirportResponse
        (
            new Guid(id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            code,
            name,
            "Example City",
            TimeZoneId: null,
            IsDeparture: true,
            IsGateway: false,
            Now,
            searchCount,
            Version: 1
        );
    }



    private static ResortResponse Resort
    (
        int id,
        string code,
        string name,
        string? shortName,
        string island,
        int? searchCount
    )
    {
        return new ResortResponse
        (
            new Guid(100 + id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            code,
            name,
            shortName,
            Brand.Sandals,
            island,
            GatewayAirportCode: null,
            DriveMinutes: null,
            OfflineSince: null,
            Now,
            searchCount,
            Version: 1
        );
    }
}
