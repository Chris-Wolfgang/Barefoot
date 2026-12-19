using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryReferenceDataStoreAirportZoneTests
{
    private static readonly Guid Field = Guid.Parse("10000000-0000-4000-8000-000000000005");

    private readonly InMemoryReferenceDataStore _store = new();



    public InMemoryReferenceDataStoreAirportZoneTests()
    {
        _store.Hold(Airport(Field, 3));
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_the_version_matches_stores_the_zone_and_raises_the_version()
    {
        var write = await _store.ChangeAirportZoneAsync(Field, 3, "America/St_Vincent", CancellationToken.None);

        Assert.Equal(new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Done, Airport(Field, 4) with { TimeZoneId = "America/St_Vincent" }), write);
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_the_airport_is_not_held_or_the_version_is_old_says_so()
    {
        Assert.Equal(ReferenceWriteOutcome.NotFound, (await _store.ChangeAirportZoneAsync(Guid.Empty, 3, "America/St_Vincent", CancellationToken.None)).Outcome);
        Assert.Equal(ReferenceWriteOutcome.Stale, (await _store.ChangeAirportZoneAsync(Field, 2, "America/St_Vincent", CancellationToken.None)).Outcome);
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_given_no_zone_or_cancelled_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("timeZoneId", () => _store.ChangeAirportZoneAsync(Field, 3, null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ChangeAirportZoneAsync(Field, 3, "America/St_Vincent", new CancellationToken(canceled: true)));
    }



    private static AirportResponse Airport(Guid id, long version)
    {
        return new AirportResponse(id, "GGG", "Example International", "Example City", TimeZoneId: null, IsDeparture: true, IsGateway: false, new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero), SearchCount: 2, version);
    }
}
