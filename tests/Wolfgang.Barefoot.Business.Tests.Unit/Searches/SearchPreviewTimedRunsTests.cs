using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// The search cost preview takes the seconds per lookup from the latest timed runs,
/// <c>run.seconds_per_lookup_runs</c> of them: their worked seconds added up over their lookups added
/// up (Barefoot#812). Today is 2027-01-01; the search makes three room lookups.
/// </summary>
public sealed class SearchPreviewTimedRunsTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly PreviewResort Bay = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), "Bay Resort", ShortName: null, GatewayAirportId: null, IsOnline: true);

    private static readonly SearchDefinition Winter = new()
    {
        Name = "Winter",
        Brand = Brand.Sandals,
        ResortIds = [Bay.ResortId],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.OneTime,
        FirstCheckIn = new DateOnly(2027, 1, 10),
        LastCheckIn = new DateOnly(2027, 1, 12),
    };

    private readonly InMemorySearchPreviewStore _store = new();

    private readonly InMemoryRunMonitorStore _runs = new();

    private readonly InMemorySettings _settings = new();



    public SearchPreviewTimedRunsTests()
    {
        _store.Hold(Bay);
    }



    [Fact]
    public async Task PreviewAsync_when_runs_are_timed_divides_their_seconds_added_up_by_their_lookups_added_up()
    {
        // 600 s over 30 lookups and 10 s over 10: 610 s over 40 is 15.25, a tenth away from zero.
        // The mean of the two runs would be 10.5.
        _runs.Hold(Run(TimeSpan.FromSeconds(600), lookups: 20, flightSets: 10));
        _runs.Hold(Run(TimeSpan.FromSeconds(10), lookups: 10, flightSets: 0));

        var preview = await Preview();

        Assert.Equal((15.3m, 1), (preview.SecondsPerLookup, preview.EstimatedMinutes));
    }



    [Fact]
    public async Task PreviewAsync_when_the_setting_is_changed_asks_for_that_many_runs()
    {
        // The runs start three, two and one hours ago; the two latest worked 9,050 s over 20 lookups.
        _settings.Set(RunSettings.SecondsPerLookupRuns, 2);
        _runs.Hold(StartedHoursAgo(3, TimeSpan.FromSeconds(30)));
        _runs.Hold(StartedHoursAgo(2, TimeSpan.FromSeconds(50)));
        _runs.Hold(StartedHoursAgo(1, TimeSpan.FromSeconds(9_000)));

        var preview = await Preview();

        Assert.Equal(2, _runs.LastTimedCount);
        Assert.Equal(452.5m, preview.SecondsPerLookup);

        static PastRun StartedHoursAgo(int hours, TimeSpan worked)
        {
            var startedUtc = Now.AddHours(-hours);

            return Run(worked, lookups: 10, flightSets: 0) with { StartedUtc = startedUtc, FinishedUtc = startedUtc + worked };
        }
    }



    [Fact]
    public async Task PreviewAsync_when_no_setting_is_stored_asks_for_five_runs()
    {
        await Preview();

        Assert.Equal(5, _runs.LastTimedCount);
    }



    [Fact]
    public async Task PreviewAsync_when_fewer_runs_are_timed_than_asked_for_averages_those_there_are()
    {
        _runs.Hold(Run(finishedAfter: null, lookups: 10, flightSets: 0));
        _runs.Hold(Run(TimeSpan.FromSeconds(600), lookups: 10, flightSets: 0));

        var preview = await Preview();

        Assert.Equal((60m, 3), (preview.SecondsPerLookup, preview.EstimatedMinutes));
    }



    [Fact]
    public async Task PreviewAsync_when_no_run_is_timed_uses_the_longest_pause_between_two_lookups()
    {
        _settings.Set(RunSettings.PolitenessDelayMs, 1_000);
        _settings.Set(RunSettings.PolitenessJitterMs, 250);
        _runs.Hold(Run(TimeSpan.FromSeconds(600), lookups: 0, flightSets: 0));

        var preview = await Preview();

        Assert.Equal(1.25m, preview.SecondsPerLookup);
    }



    private static PastRun Run(TimeSpan? finishedAfter, int lookups, int flightSets)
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
            new WorkProgress(lookups, lookups, 0),
            new WorkProgress(flightSets, flightSets, 0),
            SentDigestCount: 0,
            FailedDigestCount: 0
        );
    }



    private Task<SearchPreviewResponse> Preview()
    {
        return new SearchPreview(_store, _runs, _settings, TestClock.At(Now)).PreviewAsync(Winter, CancellationToken.None);
    }
}
