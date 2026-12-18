using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// The search editor's footer and resolved window, worked out before the search is saved
/// (Barefoot#69; #66 criterion 4). Today is 2027-01-01 and the lead is the default four days.
/// </summary>
public sealed class SearchPreviewTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Gateway = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");

    private static readonly PreviewResort Flown = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), "Flown Bay Resort", ShortName: null, Gateway, IsOnline: true);

    private static readonly PreviewResort NoGateway = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002"), "Inland Resort", ShortName: " ", GatewayAirportId: null, IsOnline: true);

    private static readonly PreviewResort Closed = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003"), "Zed Closed Resort", "zed", Gateway, IsOnline: false);

    private static readonly PreviewResort AlsoClosed = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000004"), "Another Closed Resort", ShortName: null, Gateway, IsOnline: false);

    private static readonly Guid Home1 = Guid.Parse("cccccccc-0000-0000-0000-000000000001");

    private static readonly Guid Home2 = Guid.Parse("cccccccc-0000-0000-0000-000000000002");

    /// <summary>Three check-in dates, 10 to 12 January, at two resorts of which one is offline.</summary>
    private static readonly SearchDefinition Winter = new()
    {
        Name = "Winter",
        Brand = Brand.Sandals,
        ResortIds = [Flown.ResortId, Closed.ResortId],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.OneTime,
        FirstCheckIn = new DateOnly(2027, 1, 10),
        LastCheckIn = new DateOnly(2027, 1, 12),
    };

    private readonly InMemorySearchPreviewStore _store = new();

    private readonly InMemoryRunMonitorStore _runs = new();

    private readonly InMemorySettings _settings = new();



    public SearchPreviewTests()
    {
        _store.Hold(Flown);
        _store.Hold(NoGateway);
        _store.Hold(Closed);
        _store.Hold(AlsoClosed);
    }



    [Fact]
    public async Task PreviewAsync_when_no_run_has_an_average_counts_the_online_resorts_at_the_longest_pause()
    {
        _settings.Set(RunSettings.PolitenessDelayMs, 20_000);
        _settings.Set(RunSettings.PolitenessJitterMs, 4_000);

        var preview = await Preview(Winter with { Cabin = Cabin.Economy, DepartureAirportIds = [Home1] });

        Assert.Equal
        (
            new SearchPreviewResponse
            (
                new DateOnly(2027, 1, 10),
                new DateOnly(2027, 1, 12),
                WindowPassed: false,
                ResortCount: 1,
                CheckInCount: 3,
                RoomLookupCount: 3,
                AirportCount: 0,
                FlightLookupCount: 0,
                SecondsPerLookup: 24m,
                EstimatedMinutes: 2,
                preview.OfflineResorts
            ),
            preview
        );
        Assert.Equal(["zed"], preview.OfflineResorts);
    }



    [Fact]
    public async Task PreviewAsync_when_a_finished_run_has_an_average_uses_the_most_recent_one()
    {
        _runs.Hold(Run(finishedAfter: null, done: 10));
        _runs.Hold(Run(TimeSpan.FromSeconds(600), done: 10));
        _runs.Hold(Run(TimeSpan.FromSeconds(10), done: 10));

        var preview = await Preview(Winter);

        Assert.Equal((60m, 3), (preview.SecondsPerLookup, preview.EstimatedMinutes));
    }



    [Fact]
    public async Task PreviewAsync_when_flights_are_on_counts_the_airports_of_the_resorts_with_a_gateway()
    {
        var preview = await Preview(Winter with { ResortIds = [Flown.ResortId, NoGateway.ResortId], IncludeFlights = true, Cabin = Cabin.Economy, DepartureAirportIds = [Home1, Home2] });

        Assert.Equal((2, 3, 6), (preview.ResortCount, preview.CheckInCount, preview.RoomLookupCount));
        Assert.Equal((2, 6), (preview.AirportCount, preview.FlightLookupCount));
        Assert.Empty(preview.OfflineResorts);
    }



    [Theory]
    [InlineData(Cabin.Economy, false)]
    [InlineData(null, true)]
    public async Task PreviewAsync_when_a_draft_has_flights_on_without_a_cabin_or_an_airport_counts_no_flights(Cabin? cabin, bool withAirport)
    {
        var preview = await Preview(Winter with { IncludeFlights = true, Cabin = cabin, DepartureAirportIds = withAirport ? [Home1] : [] });

        Assert.Equal((3, 0, 0), (preview.RoomLookupCount, preview.AirportCount, preview.FlightLookupCount));
    }



    [Fact]
    public async Task PreviewAsync_when_the_one_time_window_has_passed_says_so_and_counts_nothing()
    {
        var preview = await Preview(Winter with { FirstCheckIn = new DateOnly(2026, 12, 1), LastCheckIn = new DateOnly(2027, 1, 4) });

        Assert.True(preview.WindowPassed);
        Assert.Equal((null, null), (preview.FirstCheckIn, preview.LastCheckIn));
        Assert.Equal((0, 0, 0), (preview.RoomLookupCount, preview.FlightLookupCount, preview.EstimatedMinutes));
        Assert.Equal(["zed"], preview.OfflineResorts);
    }



    [Fact]
    public async Task PreviewAsync_when_a_recurring_window_has_begun_starts_it_at_the_earliest_searchable_date()
    {
        var preview = await Preview
        (
            Winter with
            {
                WindowKind = WindowKind.Recurring,
                FirstCheckIn = null,
                LastCheckIn = null,
                RecurringFirstMonth = 12,
                RecurringFirstDay = 20,
                RecurringLastMonth = 1,
                RecurringLastDay = 6,
            }
        );

        Assert.Equal((new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 6)), (preview.FirstCheckIn, preview.LastCheckIn));
        Assert.Equal(2, preview.RoomLookupCount);
    }



    [Theory]
    [InlineData(WindowKind.OneTime)]
    [InlineData(WindowKind.NotSet)]
    public async Task PreviewAsync_when_a_draft_window_is_left_out_resolves_nothing_and_counts_nothing(WindowKind kind)
    {
        var preview = await Preview(Winter with { WindowKind = kind, FirstCheckIn = null, LastCheckIn = null });

        Assert.False(preview.WindowPassed);
        Assert.Equal((null, null), (preview.FirstCheckIn, preview.LastCheckIn));
        Assert.Equal(0, preview.RoomLookupCount);
    }



    [Fact]
    public async Task PreviewAsync_when_a_draft_has_no_nights_yet_still_counts_its_lookups()
    {
        var preview = await Preview(Winter with { NightCount = 0, AdultCount = 0 });

        Assert.Equal(3, preview.RoomLookupCount);
    }



    [Fact]
    public async Task PreviewAsync_when_offline_resorts_are_named_lists_them_by_short_name_in_name_order()
    {
        var preview = await Preview(Winter with { ResortIds = [Closed.ResortId, AlsoClosed.ResortId, NoGateway.ResortId] });

        Assert.Equal(["Another Closed Resort", "zed"], preview.OfflineResorts);
    }



    [Fact]
    public async Task PreviewAsync_when_a_resort_does_not_exist_throws_choice_unknown()
    {
        var missing = Guid.Parse("aaaaaaaa-0000-0000-0000-0000000000ff");

        var failure = await Assert.ThrowsAsync<ErrorCodeException>(() => Preview(Winter with { ResortIds = [Flown.ResortId, missing] }));

        Assert.Equal(SearchStateErrors.ChoiceUnknown, failure.Code);
        Assert.Equal(SearchStateErrors.ChoiceUnknown.Format([nameof(SearchDefinition.ResortIds), missing]), failure.Message);
    }



    [Fact]
    public async Task PreviewAsync_when_a_value_is_wrong_throws_the_rule_creating_it_would_break()
    {
        var failure = await Assert.ThrowsAsync<ErrorCodeException>(() => Preview(Winter with { NightCount = -1 }));

        Assert.Equal(SearchErrors.NightsNotPositive, failure.Code);
    }



    [Fact]
    public void Constructor_when_a_dependency_is_missing_throws()
    {
        var clock = TestClock.At(Now);

        Assert.Throws<ArgumentNullException>("store", () => new SearchPreview(null!, _runs, _settings, clock));
        Assert.Throws<ArgumentNullException>("runs", () => new SearchPreview(_store, null!, _settings, clock));
        Assert.Throws<ArgumentNullException>("settings", () => new SearchPreview(_store, _runs, null!, clock));
        Assert.Throws<ArgumentNullException>("clock", () => new SearchPreview(_store, _runs, _settings, null!));
    }



    private static PastRun Run(TimeSpan? finishedAfter, int done)
    {
        return new PastRun
        (
            Guid.NewGuid(),
            "schedule",
            RunStatus.Complete,
            Now,
            ResumedUtc: null,
            Now + finishedAfter,
            WorkedSecondsBeforeResume: 0,
            AbortReason: null,
            new WorkProgress(done, done, 0),
            new WorkProgress(0, 0, 0),
            SentDigestCount: 0,
            FailedDigestCount: 0
        );
    }



    private Task<SearchPreviewResponse> Preview(SearchDefinition definition)
    {
        return new SearchPreview(_store, _runs, _settings, TestClock.At(Now)).PreviewAsync(definition, CancellationToken.None);
    }
}
