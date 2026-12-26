using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The cards a scraper skipped for a price above $99,999.99 come only with what the site showed,
/// and are handed to the store with the result (Barefoot#916).
/// </summary>
public sealed class RunResultsSkippedPriceTests
{
    private static readonly Guid RunId = Guid.Parse("152c3d4e-5667-4708-8c9a-3b4c5d6e7f80");

    private static readonly Guid RequestId = Guid.Parse("59607182-9aab-4b4c-80de-7f8091a2b3c4");

    private static readonly Guid FlightSetId = Guid.Parse("6a718293-abbc-4c5d-91ef-8091a2b3c4d5");

    private static readonly Guid Attempt = Guid.Parse("aeb5c6d7-e8f9-4a01-9b23-c4d5e6f70819");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private static readonly SkippedPrice Skipped = new(2, "OWB", "$128,418.50");

    private readonly InMemoryRunStore _store = new();

    private readonly RunResults _results;



    public RunResultsSkippedPriceTests()
    {
        _results = new RunResults(_store, TestClock.At(Now));
        _store.SetLookupAttempt(RunId, RequestId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
        _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
    }



    [Fact]
    public void StatusOf_when_skipped_prices_come_with_what_the_site_showed_is_Succeeded()
    {
        Assert.Equal(WorkStatus.Succeeded, ResultBody.StatusOf(new RoomsResult(Attempt, [], Error: null, SkippedPrices: [Skipped])));
        Assert.Equal(WorkStatus.Succeeded, ResultBody.StatusOf(new FlightsResult(Attempt, [], Error: null, SkippedPrices: [Skipped])));
    }



    [Theory]
    [InlineData("It failed.", null)]
    [InlineData(null, "Not offered.")]
    public void StatusOf_when_skipped_prices_come_without_what_the_site_showed_is_null(string? error, string? notAvailable)
    {
        Assert.Null(ResultBody.StatusOf(new RoomsResult(Attempt, Rooms: null, error, notAvailable, [Skipped])));
        Assert.Null(ResultBody.StatusOf(new FlightsResult(Attempt, Options: null, error, notAvailable, [Skipped])));
    }



    [Fact]
    public async Task ReportRoomsAsync_when_cards_were_skipped_hands_them_to_the_store()
    {
        await _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [], Error: null, SkippedPrices: [Skipped]), CancellationToken.None);

        Assert.Equal([Skipped], Assert.Single(_store.StoredRooms).SkippedPrices);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_no_card_was_skipped_hands_none_to_the_store()
    {
        await _results.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [], Error: null), CancellationToken.None);

        Assert.Empty(Assert.Single(_store.StoredRooms).SkippedPrices);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_cards_were_skipped_hands_them_to_the_store()
    {
        await _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, [], Error: null, SkippedPrices: [Skipped]), CancellationToken.None);

        Assert.Equal([Skipped], Assert.Single(_store.StoredFlights).SkippedPrices);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_no_card_was_skipped_hands_none_to_the_store()
    {
        await _results.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, [], Error: null), CancellationToken.None);

        Assert.Empty(Assert.Single(_store.StoredFlights).SkippedPrices);
    }
}
