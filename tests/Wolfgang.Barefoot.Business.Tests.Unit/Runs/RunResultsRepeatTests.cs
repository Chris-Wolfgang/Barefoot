using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The same result reported again is answered from what is stored: no write is tried for it
/// (ADR 0003).
/// </summary>
public sealed class RunResultsRepeatTests
{
    private static readonly Guid RunId = Guid.Parse("152c3d4e-5667-4708-8c9a-3b4c5d6e7f80");

    private static readonly Guid RequestId = Guid.Parse("59607182-9aab-4b4c-80de-7f8091a2b3c4");

    private static readonly Guid FlightSetId = Guid.Parse("6a718293-abbc-4c5d-91ef-8091a2b3c4d5");

    private static readonly Guid Attempt = Guid.Parse("aeb5c6d7-e8f9-4a01-9b23-c4d5e6f70819");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly RunResults _results;



    public RunResultsRepeatTests()
    {
        _results = new RunResults(_store, TestClock.At(Now));
        _store.SetLookupAttempt(RunId, RequestId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
        _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_same_result_is_reported_again_tries_no_write()
    {
        var result = new RoomsResult(Attempt, Rooms: null, Error: "The page timed out.");
        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);
        var writeTried = false;
        _store.BeforeNextStore = () => writeTried = true;

        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);

        Assert.False(writeTried);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_same_result_is_reported_again_tries_no_write()
    {
        var result = new FlightsResult(Attempt, Options: null, Error: "The page timed out.");
        await _results.ReportFlightsAsync(RunId, FlightSetId, result, CancellationToken.None);
        var writeTried = false;
        _store.BeforeNextStore = () => writeTried = true;

        await _results.ReportFlightsAsync(RunId, FlightSetId, result, CancellationToken.None);

        Assert.False(writeTried);
    }
}
