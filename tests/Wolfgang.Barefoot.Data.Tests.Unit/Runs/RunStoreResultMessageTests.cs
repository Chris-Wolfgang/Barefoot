using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// A result for a lookup the run does not have is refused with a sentence that names the run and
/// the lookup (ADR 0003). On an empty SQLite database.
/// </summary>
public sealed class RunStoreResultMessageTests
{
    private const string Hash = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";

    private static readonly Guid RunId = Guid.Parse("00000000-0000-4000-8000-000000000040");

    private static readonly Guid LookupId = Guid.Parse("00000000-0000-4000-8000-000000000050");

    private static readonly DateTimeOffset Captured = new(2026, 11, 4, 6, 41, 0, TimeSpan.Zero);



    [Fact]
    public async Task StoreRoomsAsync_when_the_run_has_no_such_lookup_names_both()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var rooms = new RoomsToStore
        {
            RunId = RunId,
            RequestId = LookupId,
            Attempt = Guid.Empty,
            Status = WorkStatus.Succeeded,
            ResultSha256 = Hash,
            CapturedUtc = Captured,
        };

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => new RunStore(context).StoreRoomsAsync(rooms, CancellationToken.None));

        Assert.Equal($"The run {RunId} has no room lookup {LookupId}.", thrown.Message);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_run_has_no_such_flight_set_names_both()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var flights = new FlightsToStore
        {
            RunId = RunId,
            FlightSetId = LookupId,
            Attempt = Guid.Empty,
            Status = WorkStatus.Succeeded,
            ResultSha256 = Hash,
            CapturedUtc = Captured,
        };

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => new RunStore(context).StoreFlightsAsync(flights, CancellationToken.None));

        Assert.Equal($"The run {RunId} has no flight set {LookupId}.", thrown.Message);
    }
}
