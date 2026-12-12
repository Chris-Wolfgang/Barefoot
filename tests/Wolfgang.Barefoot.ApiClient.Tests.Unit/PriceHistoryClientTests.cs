using System.Globalization;
using System.Net;
using Wolfgang.Barefoot.Contracts.PriceHistory;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="PriceHistoryClient"/>: each <see cref="Core.PriceHistory.IPriceHistoryService"/> call
/// becomes the operation it is bound to, signed in, with its query in the contract's formats.
/// </summary>
public sealed class PriceHistoryClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Search = Guid.Parse("90000000-0000-4000-8000-000000000009");

    private static readonly Guid Resort = Guid.Parse("a0000000-0000-4000-8000-00000000000a");

    private static readonly Guid Room = Guid.Parse("b0000000-0000-4000-8000-00000000000b");

    private static readonly Guid Airport = Guid.Parse("c0000000-0000-4000-8000-00000000000c");



    [Fact]
    public async Task GetOptionsAsync_when_called_reads_the_options_for_the_resort()
    {
        using var handler = Answering("""{"rooms":[],"checkIns":["2027-03-06"]}""");
        using var http = handler.Client(Root);

        var options = await Client(http).GetOptionsAsync(Search, Resort, CancellationToken.None);

        Assert.Equal(new DateOnly(2027, 3, 6), Assert.Single(options.CheckIns));
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/searches/{Search}/price-history/options?resortId={Resort}"), "Bearer token"),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task GetAsync_when_every_value_is_given_sends_each_in_the_contracts_format()
    {
        using var handler = Answering("""{"nightCount":7,"adultCount":2,"childCount":0,"infantCount":0,"captures":[]}""");
        using var http = handler.Client(Root);
        var query = new PriceHistoryQuery(Search, Resort, Room, new DateOnly(2027, 3, 6), Airport, new DateOnly(2026, 12, 1), PriceHistoryScope.AllUsers);

        var history = await Client(http).GetAsync(query, CancellationToken.None);

        Assert.Equal(7, history.NightCount);
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/searches/{Search}/price-history?resortId={Resort}&roomCategoryId={Room}&checkIn=2027-03-06&departureAirportId={Airport}&from=2026-12-01&scope=1"), "Bearer token"),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task GetAsync_when_the_optional_values_are_left_out_sends_only_the_rest()
    {
        using var handler = Answering("""{"nightCount":7,"adultCount":2,"childCount":0,"infantCount":0,"captures":[]}""");
        using var http = handler.Client(Root);

        await Client(http).GetAsync(new PriceHistoryQuery(Search, Resort, Room, new DateOnly(2027, 3, 6)), CancellationToken.None);

        Assert.Equal
        (
            new Uri(Root, $"api/v0/searches/{Search}/price-history?resortId={Resort}&roomCategoryId={Room}&checkIn=2027-03-06&scope=0"),
            Assert.Single(handler.Requests).Uri
        );
    }



    [Fact]
    public async Task GetAsync_when_the_culture_writes_dates_otherwise_still_sends_the_contracts_format()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("ar-SA");

        try
        {
            using var handler = Answering("""{"nightCount":7,"adultCount":2,"childCount":0,"infantCount":0,"captures":[]}""");
            using var http = handler.Client(Root);

            await Client(http).GetAsync(new PriceHistoryQuery(Search, Resort, Room, new DateOnly(2027, 3, 6)), CancellationToken.None);

            Assert.Contains("checkIn=2027-03-06&", Assert.Single(handler.Requests).Uri.Query, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }



    [Fact]
    public async Task GetAsync_when_the_query_is_missing_throws_before_sending()
    {
        using var handler = Answering("{}");
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<ArgumentNullException>("query", () => Client(http).GetAsync(null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.PriceHistory.IPriceHistoryService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).PriceHistory;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
