using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryReferenceDataStoreSurvivorTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryReferenceDataStore _store = new();



    [Fact]
    public async Task ListResortsAsync_when_counts_are_asked_keeps_the_count_the_resort_was_held_with()
    {
        _store.Hold
        (
            new ResortResponse
            (
                new Guid(101, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                "RES1",
                "Example Bay Resort",
                ShortName: null,
                Brand.Sandals,
                "South Island",
                GatewayAirportCode: null,
                DriveMinutes: null,
                OfflineSince: null,
                Now,
                SearchCount: 3,
                Version: 1
            )
        );
        Assert.True(PageQuery.TryResolve(new PageRequest(Size: 5), ReferenceLists.AirportFields, ReferenceLists.ByCode, out var query));

        var page = await _store.ListResortsAsync(find: null, query, withSearchCounts: true, CancellationToken.None);

        Assert.Equal(3, Assert.Single(page.Items).SearchCount);
    }
}
