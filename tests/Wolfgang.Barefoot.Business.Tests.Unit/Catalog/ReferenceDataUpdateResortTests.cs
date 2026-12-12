using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// An Admin sets a resort's short name and drive time at the version they read it at (Barefoot#91).
/// </summary>
public sealed class ReferenceDataUpdateResortTests
{
    private static readonly Guid Bay = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemoryReferenceDataStore _store = new();

    private readonly ReferenceData _data;



    public ReferenceDataUpdateResortTests()
    {
        _store.Hold(Resort(Bay, 3));
        _data = new ReferenceData(_store);
    }



    [Fact]
    public async Task UpdateResortAsync_when_the_values_are_valid_stores_them_trimmed_and_answers_the_new_version()
    {
        var updated = await _data.UpdateResortAsync(Bay, 3, new UpdateResortRequest("  Bay  ", 25), CancellationToken.None);

        Assert.Equal(("Bay", 25, 4L), (updated.ShortName, updated.DriveMinutes, updated.Version));
    }



    [Fact]
    public async Task UpdateResortAsync_when_a_value_is_not_valid_refuses_it_and_stores_nothing()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _data.UpdateResortAsync(Bay, 3, new UpdateResortRequest(" ", 25), CancellationToken.None));

        Assert.Same(ReferenceErrors.ShortNameRequired, refused.Code);
        Assert.Equal(ReferenceWriteOutcome.Done, (await _store.ChangeResortAsync(Bay, 3, new ResortEdit("Bay", 25), CancellationToken.None)).Outcome);
    }



    [Fact]
    public async Task UpdateResortAsync_when_there_is_no_such_resort_is_not_found_naming_it()
    {
        var unknown = Guid.Parse("10000000-0000-4000-8000-000000000099");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _data.UpdateResortAsync(unknown, 3, new UpdateResortRequest("Bay", 25), CancellationToken.None));

        Assert.Same(ReferenceErrors.ResortNotFound, refused.Code);
        Assert.Equal($"There is no resort {unknown}.", refused.Message);
    }



    [Fact]
    public async Task UpdateResortAsync_when_the_resort_changed_since_it_was_read_fails_the_precondition()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _data.UpdateResortAsync(Bay, 2, new UpdateResortRequest("Bay", 25), CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }



    private static ResortResponse Resort(Guid id, long version)
    {
        return new ResortResponse
        (
            id,
            "RES1",
            "Example Bay Resort",
            ShortName: null,
            Brand.Sandals,
            "North Island",
            GatewayAirportCode: "GGG",
            DriveMinutes: null,
            OfflineSince: null,
            new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero),
            SearchCount: 2,
            version
        );
    }
}
