using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A result the store refused although the work, read again, says it could still be stored: the
/// row changed twice. The worker is told its attempt was superseded and reports again.
/// </summary>
public sealed class RunResultsChangedTwiceTests
{
    private static readonly Guid RunId = Guid.Parse("7b8293a4-bccd-4d6e-a2f0-91a2b3c4d5e6");

    private static readonly Guid RequestId = Guid.Parse("8c93a4b5-cdde-4e7f-b301-a2b3c4d5e6f7");

    private static readonly Guid FlightSetId = Guid.Parse("9da4b5c6-deef-4f80-8412-b3c4d5e6f708");

    private static readonly Guid Attempt = Guid.Parse("aeb5c6d7-eff0-4091-9523-c4d5e6f70819");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly ChangedTwiceRunStore _store = new();

    private readonly RunResults _results;



    public RunResultsChangedTwiceTests()
    {
        _results = new RunResults(_store, TestClock.At(Now));
        _store.Inner.SetLookupAttempt(RunId, RequestId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
        _store.Inner.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_write_is_refused_but_the_row_reads_as_before_says_the_attempt_was_superseded()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync
            (
                RunId,
                RequestId,
                new RoomsResult(Attempt, Rooms: null, Error: "The page timed out."),
                CancellationToken.None
            )
        );

        Assert.Same(RunErrors.AttemptSuperseded, exception.Code);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_write_is_refused_but_the_row_reads_as_before_says_the_attempt_was_superseded()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync
            (
                RunId,
                FlightSetId,
                new FlightsResult(Attempt, Options: null, Error: "The page timed out."),
                CancellationToken.None
            )
        );

        Assert.Same(RunErrors.AttemptSuperseded, exception.Code);
    }
}
