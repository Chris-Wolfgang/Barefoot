using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A reported result is stored once for the current attempt; the same one again changes nothing; a
/// different one, a late one and one that says nothing are refused (ADR 0003; ADR 0012 §4).
/// </summary>
public sealed class RunResultsTests
{
    private static readonly Guid RunId = Guid.Parse("152c3d4e-5667-4708-8c9a-3b4c5d6e7f80");

    private static readonly Guid OtherRunId = Guid.Parse("263d4e5f-6778-4819-9dab-4c5d6e7f8091");

    private static readonly Guid RequestId = Guid.Parse("59607182-9aab-4b4c-80de-7f8091a2b3c4");

    private static readonly Guid FlightSetId = Guid.Parse("6a718293-abbc-4c5d-91ef-8091a2b3c4d5");

    private static readonly Guid Attempt = Guid.Parse("aeb5c6d7-e8f9-4a01-9b23-c4d5e6f70819");

    private static readonly Guid EarlierAttempt = Guid.Parse("bfc6d7e8-f9a0-4b12-8c34-d5e6f708192a");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly RunResults _results;



    public RunResultsTests()
    {
        _results = new RunResults(_store, TestClock.At(Now));
        _store.SetLookupAttempt(RunId, RequestId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
        _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new RunResults(null!, TestClock.Create()));
        Assert.Throws<ArgumentNullException>("clock", () => new RunResults(_store, null!));
    }



    [Fact]
    public async Task ReportRoomsAsync_when_rooms_were_found_stores_them_as_succeeded()
    {
        var result = new RoomsResult(Attempt, [Room()], Error: null);

        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);

        var stored = Assert.Single(_store.StoredRooms);
        Assert.Equal(RunId, stored.RunId);
        Assert.Equal(RequestId, stored.RequestId);
        Assert.Equal(WorkStatus.Succeeded, stored.Status);
        Assert.Equal(ResultBody.Sha256Of(result), stored.ResultSha256);
        Assert.Equal(Now, stored.CapturedUtc);
        Assert.Null(stored.Note);
        Assert.Same(result.Rooms, stored.Rooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_site_listed_no_room_stores_a_success_with_no_rooms()
    {
        await _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [], Error: null), CancellationToken.None);

        var stored = Assert.Single(_store.StoredRooms);
        Assert.Equal(WorkStatus.Succeeded, stored.Status);
        Assert.Empty(stored.Rooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_lookup_failed_stores_the_error_and_no_rooms()
    {
        var result = new RoomsResult(Attempt, Rooms: null, "  The page timed out. ");

        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);

        var stored = Assert.Single(_store.StoredRooms);
        Assert.Equal(WorkStatus.Failed, stored.Status);
        Assert.Equal("The page timed out.", stored.Note);
        Assert.Empty(stored.Rooms);
        Assert.Equal(ResultBody.Sha256Of(result), stored.ResultSha256);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_site_does_not_offer_the_stay_stores_what_it_said()
    {
        var result = new RoomsResult(Attempt, Rooms: null, Error: null, "The resort is closed for the season.");

        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);

        var stored = Assert.Single(_store.StoredRooms);
        Assert.Equal(WorkStatus.NotAvailable, stored.Status);
        Assert.Equal("The resort is closed for the season.", stored.Note);
        Assert.Empty(stored.Rooms);
    }



    [Theory]
    [InlineData(2000, 2000)]
    [InlineData(2001, 2000)]
    [InlineData(5000, 2000)]
    public async Task ReportRoomsAsync_when_the_error_is_longer_than_the_row_keeps_cuts_it(int length, int kept)
    {
        var result = new RoomsResult(Attempt, Rooms: null, new string('x', length));

        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);

        Assert.Equal(new string('x', kept), Assert.Single(_store.StoredRooms).Note);
        Assert.Equal(2000, RoomsToStore.MaxNoteLength);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_same_result_is_reported_again_stores_it_once()
    {
        var result = new RoomsResult(Attempt, [Room()], Error: null);

        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);
        await _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [Room()], Error: null), CancellationToken.None);

        Assert.Single(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_same_result_is_stored_between_the_check_and_the_write_stores_nothing_more()
    {
        var result = new RoomsResult(Attempt, [Room()], Error: null);
        _store.BeforeNextStore = () => _store.SetLookupAttempt(RunId, RequestId, new WorkAttempt(Attempt, LeaseExpiresUtc: null, ResultBody.Sha256Of(result)));

        await _results.ReportRoomsAsync(RunId, RequestId, result, CancellationToken.None);

        Assert.Empty(_store.StoredRooms);
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReportRoomsAsync_when_something_else_is_stored_between_the_check_and_the_write_is_refused_as_it_would_have_been(bool isNewAttempt)
    {
        var after = isNewAttempt
            ? new WorkAttempt(EarlierAttempt, Now.AddMinutes(5), ResultSha256: null)
            : new WorkAttempt(Attempt, LeaseExpiresUtc: null, "another result");
        _store.BeforeNextStore = () => _store.SetLookupAttempt(RunId, RequestId, after);

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [Room()], Error: null), CancellationToken.None)
        );

        Assert.Same(isNewAttempt ? RunErrors.AttemptSuperseded : RunErrors.ResultConflict, exception.Code);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_a_result_is_stored_between_the_check_and_the_write_answers_from_what_is_stored()
    {
        var result = new FlightsResult(Attempt, [Itinerary()], Error: null);
        _store.BeforeNextStore = () => _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, LeaseExpiresUtc: null, ResultBody.Sha256Of(result)));
        await _results.ReportFlightsAsync(RunId, FlightSetId, result, CancellationToken.None);
        _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
        _store.BeforeNextStore = () => _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, LeaseExpiresUtc: null, "another result"));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync(RunId, FlightSetId, result, CancellationToken.None)
        );

        Assert.Same(RunErrors.ResultConflict, exception.Code);
        Assert.Empty(_store.StoredFlights);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_a_different_result_is_reported_for_the_attempt_is_a_conflict()
    {
        await _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [Room()], Error: null), CancellationToken.None);

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [], Error: null), CancellationToken.None)
        );

        Assert.Same(RunErrors.ResultConflict, exception.Code);
        Assert.Single(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_attempt_is_not_the_current_one_is_superseded_and_stores_nothing()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(EarlierAttempt, [Room()], Error: null), CancellationToken.None)
        );

        Assert.Same(RunErrors.AttemptSuperseded, exception.Code);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_lease_ran_out_is_superseded_and_stores_nothing()
    {
        _store.SetLookupAttempt(RunId, RequestId, new WorkAttempt(Attempt, Now, ResultSha256: null));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [Room()], Error: null), CancellationToken.None)
        );

        Assert.Same(RunErrors.AttemptSuperseded, exception.Code);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_run_has_no_such_lookup_is_refused_with_not_found()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync(OtherRunId, RequestId, new RoomsResult(Attempt, [Room()], Error: null), CancellationToken.None)
        );
        var swapped = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync(RunId, FlightSetId, new RoomsResult(Attempt, [Room()], Error: null), CancellationToken.None)
        );

        Assert.Same(RunErrors.WorkNotFound, exception.Code);
        Assert.Equal($"There is no lookup {RequestId} in the run {OtherRunId}.", exception.Message);
        Assert.Same(RunErrors.WorkNotFound, swapped.Code);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_result_does_not_say_exactly_one_thing_is_refused_and_stores_nothing()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [Room()], "It also failed."), CancellationToken.None)
        );

        Assert.Same(RunErrors.ResultInvalid, exception.Code);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_result_is_null_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "result",
            () => _results.ReportRoomsAsync(RunId, RequestId, null!, CancellationToken.None)
        );
    }



    [Fact]
    public async Task ReportFlightsAsync_when_round_trips_were_found_stores_them_as_succeeded()
    {
        var result = new FlightsResult(Attempt, [Itinerary()], Error: null);

        await _results.ReportFlightsAsync(RunId, FlightSetId, result, CancellationToken.None);

        var stored = Assert.Single(_store.StoredFlights);
        Assert.Equal(RunId, stored.RunId);
        Assert.Equal(FlightSetId, stored.FlightSetId);
        Assert.Equal(WorkStatus.Succeeded, stored.Status);
        Assert.Equal(ResultBody.Sha256Of(result), stored.ResultSha256);
        Assert.Equal(Now, stored.CapturedUtc);
        Assert.Null(stored.Note);
        Assert.Same(result.Options, stored.Options);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_lookup_failed_stores_the_error_cut_to_the_column_and_no_round_trip()
    {
        var result = new FlightsResult(Attempt, Options: null, " " + new string('x', 2001));

        await _results.ReportFlightsAsync(RunId, FlightSetId, result, CancellationToken.None);

        var stored = Assert.Single(_store.StoredFlights);
        Assert.Equal(WorkStatus.Failed, stored.Status);
        Assert.Equal(new string('x', 2000), stored.Note);
        Assert.Empty(stored.Options);
        Assert.Equal(2000, FlightsToStore.MaxNoteLength);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_site_offers_no_flights_stores_what_it_said()
    {
        var result = new FlightsResult(Attempt, Options: null, Error: null, "Flights are not on sale yet.");

        await _results.ReportFlightsAsync(RunId, FlightSetId, result, CancellationToken.None);

        var stored = Assert.Single(_store.StoredFlights);
        Assert.Equal(WorkStatus.NotAvailable, stored.Status);
        Assert.Equal("Flights are not on sale yet.", stored.Note);
        Assert.Empty(stored.Options);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_same_result_is_reported_again_stores_it_once_and_a_different_one_is_a_conflict()
    {
        await _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, [Itinerary()], Error: null), CancellationToken.None);
        await _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, [Itinerary()], Error: null), CancellationToken.None);

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, [], Error: null), CancellationToken.None)
        );

        Assert.Same(RunErrors.ResultConflict, exception.Code);
        Assert.Single(_store.StoredFlights);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_attempt_is_not_the_current_one_or_its_lease_ran_out_is_superseded()
    {
        var earlier = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(EarlierAttempt, [], Error: null), CancellationToken.None)
        );
        _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Now, ResultSha256: null));
        var late = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, [], Error: null), CancellationToken.None)
        );

        Assert.Same(RunErrors.AttemptSuperseded, earlier.Code);
        Assert.Same(RunErrors.AttemptSuperseded, late.Code);
        Assert.Empty(_store.StoredFlights);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_run_has_no_such_flight_set_is_refused_with_not_found()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync(OtherRunId, FlightSetId, new FlightsResult(Attempt, [], Error: null), CancellationToken.None)
        );
        var swapped = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync(RunId, RequestId, new FlightsResult(Attempt, [], Error: null), CancellationToken.None)
        );

        Assert.Same(RunErrors.WorkNotFound, exception.Code);
        Assert.Equal($"There is no lookup {FlightSetId} in the run {OtherRunId}.", exception.Message);
        Assert.Same(RunErrors.WorkNotFound, swapped.Code);
        Assert.Empty(_store.StoredFlights);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_result_says_nothing_or_is_null_is_refused_and_stores_nothing()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, Options: null, Error: null), CancellationToken.None)
        );
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "result",
            () => _results.ReportFlightsAsync(RunId, FlightSetId, null!, CancellationToken.None)
        );

        Assert.Same(RunErrors.ResultInvalid, exception.Code);
        Assert.Empty(_store.StoredFlights);
    }



    private static ScrapedItinerary Itinerary()
    {
        var leg = new ScrapedLeg
        (
            "XX",
            "123",
            "XX",
            "Main Cabin",
            "Y",
            new DateOnly(2027, 3, 10),
            new TimeOnly(8, 5),
            "HHH",
            new TimeOnly(12, 40),
            "GGG",
            IsOvernight: false
        );

        return new ScrapedItinerary
        (
            912.40m,
            "BV",
            new ScrapedDirection([leg], IsOvernight: false),
            new ScrapedDirection([leg], IsOvernight: false)
        );
    }



    private static ScrapedRoom Room()
    {
        return new ScrapedRoom
        (
            "BV",
            "Beachfront Villa",
            "Butler",
            4100.00m,
            IsSoldOut: false,
            RemainingRoomCount: 2,
            "Ocean",
            "Villa",
            ["Private pool"]
        );
    }
}
