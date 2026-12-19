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
            store.Hold(new AirportResponse(Guid.NewGuid(), code, "Field " + code, "Example City", TimeZoneId: null, IsDeparture: true, IsGateway: false, Now, SearchCount: 0, Version: 1));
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
    public async Task ListAirportsAsync_when_the_cursor_has_the_same_text_accepts_it_for_an_Admin_too()
    {
        var first = await _data.ListAirportsAsync("Field", new PageRequest(Size: 1), forAdmin: false, CancellationToken.None);

        var second = await _data.ListAirportsAsync("Field", new PageRequest(first.NextCursor, Size: 1), forAdmin: true, CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BBB")]
    public async Task ListAirportsAsync_when_the_cursor_has_other_text_refuses_it(string? find)
    {
        var first = await _data.ListAirportsAsync("Field", new PageRequest(Size: 1), forAdmin: false, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _data.ListAirportsAsync(find, new PageRequest(first.NextCursor, Size: 1), forAdmin: false, CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task ListResortsAsync_when_the_cursor_has_the_same_text_accepts_it()
    {
        var first = await _data.ListResortsAsync("Example", new PageRequest(Size: 1), forAdmin: true, CancellationToken.None);

        var second = await _data.ListResortsAsync("Example", new PageRequest(first.NextCursor, Size: 1), forAdmin: false, CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
    }



    [Fact]
    public async Task ListResortsAsync_when_the_cursor_has_other_text_refuses_it()
    {
        var first = await _data.ListResortsAsync("Example", new PageRequest(Size: 1), forAdmin: false, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _data.ListResortsAsync(null, new PageRequest(first.NextCursor, Size: 1), forAdmin: false, CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }
}
