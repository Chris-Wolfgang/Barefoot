using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

public sealed class ReferenceDataTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryReferenceDataStore _store = new();

    private readonly ReferenceData _data;



    public ReferenceDataTests()
    {
        _data = new ReferenceData(_store);

        foreach (var code in new[] { "CCC", "AAA", "BBB" })
        {
            _store.Hold(new AirportResponse(Guid.NewGuid(), code, "Field " + code, "Example City", TimeZoneId: null, IsDeparture: true, IsGateway: false, Now, SearchCount: 3, Version: 1));
        }

        foreach (var code in new[] { "RES2", "RES1" })
        {
            _store.Hold
            (
                new ResortResponse
                (
                    Guid.NewGuid(),
                    code,
                    "Example " + code,
                    ShortName: null,
                    Brand.Sandals,
                    "Example Island",
                    GatewayAirportCode: "AAA",
                    DriveMinutes: null,
                    OfflineSince: null,
                    Now,
                    SearchCount: 2,
                    Version: 1
                )
            );
        }
    }



    [Fact]
    public async Task GetStatusAsync_when_the_data_was_refreshed_says_when_and_nothing_otherwise()
    {
        var never = await _data.GetStatusAsync(CancellationToken.None);
        _store.LastRefresh = Now;

        var refreshed = await _data.GetStatusAsync(CancellationToken.None);

        Assert.Null(never.LastRefreshedUtc);
        Assert.Equal(Now, refreshed.LastRefreshedUtc);
    }



    [Fact]
    public async Task ListAirportsAsync_when_nothing_is_asked_for_gives_the_first_page_by_code()
    {
        var page = await _data.ListAirportsAsync(find: null, new PageRequest(), forAdmin: false, CancellationToken.None);

        Assert.Equal(["AAA", "BBB", "CCC"], page.Items.Select(airport => airport.Code));
        Assert.Equal(3, page.TotalCount);
    }



    [Fact]
    public async Task ListAirportsAsync_when_a_page_and_text_are_asked_for_follows_them()
    {
        var first = await _data.ListAirportsAsync(find: "Field", new PageRequest(Sort: "-code", Size: 2), forAdmin: false, CancellationToken.None);
        var second = await _data.ListAirportsAsync(find: "Field", new PageRequest(After: first.NextCursor, Sort: "-code", Size: 2), forAdmin: false, CancellationToken.None);
        var found = await _data.ListAirportsAsync(find: "BBB", new PageRequest(), forAdmin: false, CancellationToken.None);

        Assert.Equal(["CCC", "BBB"], first.Items.Select(airport => airport.Code));
        Assert.Equal(["AAA"], second.Items.Select(airport => airport.Code));
        Assert.Equal("BBB", Assert.Single(found.Items).Code);
    }



    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, null)]
    public async Task ListAirportsAsync_when_the_caller_is_or_is_not_an_admin_gives_or_withholds_the_search_counts(bool forAdmin, int? count)
    {
        var page = await _data.ListAirportsAsync(find: null, new PageRequest(), forAdmin, CancellationToken.None);

        Assert.All(page.Items, airport => Assert.Equal(count, airport.SearchCount));
    }



    [Fact]
    public async Task ListResortsAsync_when_asked_gives_the_resorts_by_code_with_counts_for_an_admin_only()
    {
        var forAdmin = await _data.ListResortsAsync(find: null, new PageRequest(Size: 1), forAdmin: true, CancellationToken.None);
        var forUser = await _data.ListResortsAsync(find: "RES2", new PageRequest(), forAdmin: false, CancellationToken.None);

        Assert.Equal("RES1", Assert.Single(forAdmin.Items).Code);
        Assert.Equal(2, forAdmin.Items[0].SearchCount);
        Assert.NotNull(forAdmin.NextCursor);
        Assert.Equal("RES2", Assert.Single(forUser.Items).Code);
        Assert.Null(forUser.Items[0].SearchCount);
    }



    [Theory]
    [InlineData("not a cursor!", null, null)]
    [InlineData(null, "name", null)]
    [InlineData(null, null, 0)]
    public async Task ListAirportsAsync_when_the_page_asked_for_is_not_valid_is_refused_as_malformed(string? after, string? sort, int? size)
    {
        var request = new PageRequest(After: after, Sort: sort, Size: size);

        var airports = await Assert.ThrowsAsync<ErrorCodeException>(() => _data.ListAirportsAsync(find: null, request, forAdmin: false, CancellationToken.None));
        var resorts = await Assert.ThrowsAsync<ErrorCodeException>(() => _data.ListResortsAsync(find: null, request, forAdmin: false, CancellationToken.None));

        Assert.Same(PageErrors.Malformed, airports.Code);
        Assert.Same(PageErrors.Malformed, resorts.Code);
    }



    [Fact]
    public async Task ListAirportsAsync_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new ReferenceData(null!));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => _data.ListAirportsAsync(find: null, null!, forAdmin: false, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => _data.ListResortsAsync(find: null, null!, forAdmin: false, CancellationToken.None));
    }
}
