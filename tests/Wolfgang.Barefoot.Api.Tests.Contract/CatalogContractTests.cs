using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The catalog operations, through the real <see cref="ApiClient.ApiClient"/> to the real host and a
/// database (ADR 0010 §5): the scraper sends what the site lists.
/// </summary>
public sealed class CatalogContractTests
{
    private static readonly AirportSnapshotEntry Kingston = new("KIN", "Norman Manley International", "Kingston", null, "Jamaica");



    [Fact]
    public async Task RefreshAirportsAsync_when_an_airport_is_new_adds_it_once()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var first = await client.Catalog.RefreshAirportsAsync(new AirportSnapshot([Kingston]), CancellationToken.None);
        var second = await client.Catalog.RefreshAirportsAsync(new AirportSnapshot([Kingston]), CancellationToken.None);

        Assert.Equal((1, 0), (first.AddedCount, second.AddedCount));
    }



    [Fact]
    public async Task RefreshResortsAsync_when_one_resort_is_new_adds_only_that_one()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var snapshot = new ResortSnapshot
        (
            [
                new ResortSnapshotEntry("RES1", "Example Bay Resort", Brand.Sandals, "Example Island", null),
                new ResortSnapshotEntry("RES2", "Second Bay Resort", Brand.Sandals, "Example Island", null),
            ]
        );

        var refreshed = await client.Catalog.RefreshResortsAsync(snapshot, CancellationToken.None);

        Assert.Equal(1, refreshed.AddedCount);
    }
}
