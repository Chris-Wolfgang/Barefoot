using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The price-history operations, through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real host
/// and a database (ADR 0010 §5).
/// </summary>
public sealed class PriceHistoryContractTests
{
    [Fact]
    public async Task GetOptionsAsync_when_the_search_never_ran_offers_no_room_and_no_date()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var search = await client.Searches.CreateAsync(SearchContractTests.Winter, ownerId: null, CancellationToken.None);

        var options = await client.PriceHistory.GetOptionsAsync(search.Id, ContractHost.ResortId, CancellationToken.None);

        Assert.Empty(options.Rooms);
        Assert.Empty(options.CheckIns);
    }



    [Fact]
    public async Task GetAsync_when_nothing_was_captured_gives_the_party_of_the_search_and_no_capture()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var search = await client.Searches.CreateAsync(SearchContractTests.Winter, ownerId: null, CancellationToken.None);

        var history = await client.PriceHistory.GetAsync
        (
            new PriceHistoryQuery(search.Id, ContractHost.ResortId, Guid.NewGuid(), new DateOnly(2027, 1, 10)),
            CancellationToken.None
        );

        Assert.Equal((7, 2), (history.NightCount, history.AdultCount));
        Assert.Empty(history.Captures);
    }



    [Fact]
    public async Task GetOptionsAsync_when_no_search_has_the_id_throws_404()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.PriceHistory.GetOptionsAsync(Guid.NewGuid(), ContractHost.ResortId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, failure.Status);
    }
}
