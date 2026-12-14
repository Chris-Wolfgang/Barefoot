using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// A cursor of the airports or resorts belongs to the text it was issued under (Barefoot#133).
/// </summary>
public sealed class ReferenceDataCursorFilterTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly ReferenceData _data;



    public ReferenceDataCursorFilterTests()
    {
        var store = new InMemoryReferenceDataStore();

        foreach (var code in new[] { "AAA", "BBB", "CCC" })
        {
            store.Hold(new AirportResponse(Guid.NewGuid(), code, "Field " + code, TimeZoneId: null, IsDeparture: true, IsGateway: false, Now, SearchCount: 0, Version: 1));
            store.Hold
            (
                new ResortResponse
                (
                    Guid.NewGuid(),
                    "R" + code,
                    "Example " + code,
                    ShortName: null,
                    Brand.Sandals,
                    "Example Island",
                    GatewayAirportCode: "AAA",
                    DriveMinutes: null,
                    OfflineSince: null,
                    Now,
                    SearchCount: 0,
                    Version: 1
                )
            );
        }

        _data = new ReferenceData(store);
    }



    [Fact]
    public async Task An_airport_cursor_is_accepted_under_the_text_it_was_issued_under_and_by_an_Admin()
    {
        var first = await _data.ListAirportsAsync("Field", new PageRequest(Size: 1), forAdmin: false, CancellationToken.None);

        var second = await _data.ListAirportsAsync("Field", new PageRequest(first.NextCursor, Size: 1), forAdmin: true, CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BBB")]
    public async Task An_airport_cursor_is_refused_under_other_text(string? find)
    {
        var first = await _data.ListAirportsAsync("Field", new PageRequest(Size: 1), forAdmin: false, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _data.ListAirportsAsync(find, new PageRequest(first.NextCursor, Size: 1), forAdmin: false, CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task A_resort_cursor_is_accepted_under_the_text_it_was_issued_under()
    {
        var first = await _data.ListResortsAsync("Example", new PageRequest(Size: 1), forAdmin: true, CancellationToken.None);

        var second = await _data.ListResortsAsync("Example", new PageRequest(first.NextCursor, Size: 1), forAdmin: false, CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
    }



    [Fact]
    public async Task A_resort_cursor_is_refused_under_other_text()
    {
        var first = await _data.ListResortsAsync("Example", new PageRequest(Size: 1), forAdmin: false, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _data.ListResortsAsync(null, new PageRequest(first.NextCursor, Size: 1), forAdmin: false, CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }
}
