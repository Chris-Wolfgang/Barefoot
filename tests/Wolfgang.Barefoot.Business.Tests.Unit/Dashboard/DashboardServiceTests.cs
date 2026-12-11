using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Dashboard;

/// <summary>
/// The Dashboard service builds the caller's Dashboard from their own searches and the digests sent
/// to them, reading what a run found as the Results screen does (DESIGN §12; Barefoot#112).
/// </summary>
public sealed class DashboardServiceTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid South = Guid.Parse("10000000-0000-4000-8000-000000000002");

    private static readonly Guid Stay = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid Earlier = Guid.Parse("50000000-0000-4000-8000-000000000001");

    private static readonly Guid Latest = Guid.Parse("50000000-0000-4000-8000-000000000002");

    private static readonly Guid Running = Guid.Parse("50000000-0000-4000-8000-000000000003");

    private static readonly Guid EarlierPart = Guid.Parse("51000000-0000-4000-8000-000000000001");

    private static readonly Guid LatestPart = Guid.Parse("51000000-0000-4000-8000-000000000002");

    private static readonly Guid RunningPart = Guid.Parse("51000000-0000-4000-8000-000000000003");

    private static readonly Guid Digest = Guid.Parse("52000000-0000-4000-8000-000000000001");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDashboardStore _store = new();

    private readonly InMemoryResultStore _results = new();

    private readonly InMemoryDigestSource _source = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };

    private readonly DashboardService _service;



    public DashboardServiceTests()
    {
        _results.HoldSearch(Mine, Pat);
        _results.HoldRun(Mine, Earlier, new ResultRunResponse(EarlierPart, Started.AddDays(-7), RunStatus.Complete));
        _results.HoldRun(Mine, Latest, new ResultRunResponse(LatestPart, Started, RunStatus.Complete));

        _source.Hold(Latest, Search());
        _source.HoldFound
        (
            Latest,
            Mine,
            [
                Room(1, North, "Garden room", 4800m) with { Level = Club },
                Room(2, North, "Beachfront suite", 6100m) with { Level = Club },
                Room(3, South, "Ocean villa", 4500m),
                Room(4, South, "Garden room", 5000m) with { Level = Club, CheckIn = CheckIn.AddDays(7) },
            ]
        );
        _source.Hold(Earlier, Search() with { RunStartedUtc = Started.AddDays(-7) });
        _source.HoldFound
        (
            Earlier,
            Mine,
            [
                Room(11, North, "Garden room", 4900m) with { Level = Club },
                Room(12, North, "Beachfront suite", 6300m) with { Level = Club },
                Room(13, South, "Ocean villa", 4700m),
            ]
        );
        _source.HoldPreviousRun(Latest, Mine, Earlier);

        _service = new DashboardService(_store, _results, _source, _caller);
    }



    [Fact]
    public async Task GetAsync_when_the_caller_has_runs_and_a_digest_fills_the_strip_the_movers_and_the_latest_digest()
    {
        _store.Strip = new DashboardStrip(2, Started, Started.AddHours(1));
        _store.LatestDigest = new SentDigest(Digest, LatestPart, Started.AddHours(1));
        _store.Recent.Add(Facts(Latest, LatestPart, RunStatus.Complete, Started));
        _store.Recent.Add(Facts(Earlier, EarlierPart, RunStatus.Complete, Started.AddDays(-7)));

        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Equal((2, Started, null, Started.AddHours(1)), (dashboard.ActiveSearchCount, dashboard.LastSearchedUtc, dashboard.NextRunUtc, dashboard.LastDigestUtc));
        Assert.Equal(Started.AddDays(-7), dashboard.MoversSinceUtc);
        Assert.Equal
        (
            [
                new PriceMoverResponse(LatestPart, "North Bay", "Beachfront suite", CheckIn, 7, -200m),
                new PriceMoverResponse(LatestPart, "North Bay", "Garden room", CheckIn, 7, -100m),
            ],
            dashboard.Movers
        );
        Assert.Equal(new LatestDigestResponse(Digest, LatestPart, "Winter week", Started.AddHours(1), 3, 4800m, 2), dashboard.LatestDigest);
        Assert.Equal((Pat, 2), (_store.LastPersonId, _store.LastRunCount));
    }



    [Fact]
    public async Task GetAsync_when_the_latest_run_is_in_progress_compares_the_latest_finished_one()
    {
        _store.Recent.Add(Facts(Running, RunningPart, RunStatus.InProgress, Started.AddDays(1)));
        _store.Recent.Add(Facts(Latest, LatestPart, RunStatus.Complete, Started));

        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Equal([-200m, -100m], dashboard.Movers.Select(mover => mover.ChangeAmount));
        Assert.Equal(Started.AddDays(-7), dashboard.MoversSinceUtc);
    }



    [Fact]
    public async Task GetAsync_when_the_latest_finished_run_skipped_the_search_has_no_movers()
    {
        _store.Recent.Add(Facts(Latest, LatestPart, RunStatus.Complete, Started) with { SkipReason = "window passed" });

        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Empty(dashboard.Movers);
        Assert.Null(dashboard.MoversSinceUtc);
    }



    [Fact]
    public async Task GetAsync_when_the_latest_finished_run_has_no_run_before_it_has_no_movers()
    {
        _store.Recent.Add(Facts(Earlier, EarlierPart, RunStatus.Complete, Started.AddDays(-7)));

        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Empty(dashboard.Movers);
        Assert.Null(dashboard.MoversSinceUtc);
    }



    [Fact]
    public async Task GetAsync_when_the_caller_has_nothing_answers_an_empty_Dashboard()
    {
        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Equal
        (
            new DashboardResponse(0, LastSearchedUtc: null, NextRunUtc: null, LastDigestUtc: null, MoversSinceUtc: null, [], LatestDigest: null),
            dashboard with { Movers = [] }
        );
        Assert.Empty(dashboard.Movers);
    }



    [Fact]
    public async Task GetAsync_when_the_latest_digest_reports_on_another_owners_search_still_describes_it()
    {
        _caller.PersonId = Kim;
        _store.LatestDigest = new SentDigest(Digest, LatestPart, Started.AddHours(1));

        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Equal("Winter week", dashboard.LatestDigest?.SearchName);
        Assert.Equal(Kim, _store.LastPersonId);
    }



    [Fact]
    public async Task GetAsync_when_the_latest_digests_run_cannot_be_read_has_no_latest_digest()
    {
        _store.LatestDigest = new SentDigest(Digest, RunningPart, Started.AddHours(1));

        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Null(dashboard.LatestDigest);
    }



    [Fact]
    public async Task GetAsync_when_the_latest_digest_matched_nothing_counts_nothing()
    {
        _source.HoldFound(Latest, Mine, [Room(3, South, "Ocean villa", 4500m)]);
        _store.LatestDigest = new SentDigest(Digest, LatestPart, Started.AddHours(1));

        var dashboard = await _service.GetAsync(CancellationToken.None);

        Assert.Equal(new LatestDigestResponse(Digest, LatestPart, "Winter week", Started.AddHours(1), 0, null, 0), dashboard.LatestDigest);
    }



    [Fact]
    public async Task GetAsync_when_the_caller_is_not_a_person_refuses()
    {
        _caller.PersonId = null;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetAsync(CancellationToken.None));

        Assert.Same(GeneralErrors.NotSignedIn, refused.Code);
    }



    [Fact]
    public async Task ListRecentResultsAsync_when_the_caller_has_runs_lists_each_with_its_cheapest_total_and_change()
    {
        _store.Recent.Add(Facts(Latest, LatestPart, RunStatus.Complete, Started) with { LastCapturedUtc = Started.AddSeconds(61) });
        _store.Recent.Add(Facts(Earlier, EarlierPart, RunStatus.Complete, Started.AddDays(-7)));

        var recent = await _service.ListRecentResultsAsync(CancellationToken.None);

        Assert.Equal([LatestPart, EarlierPart], recent.Select(row => row.SearchRunId));
        Assert.Equal([4800m, 4900m], recent.Select(row => row.CheapestTotalAmount));
        Assert.Equal([-100m, null], recent.Select(row => row.ChangeAmount));
        Assert.Equal([2, null], recent.Select(row => row.DurationMinutes));
        Assert.Equal((Pat, DashboardService.RecentRunCount), (_store.LastPersonId, _store.LastRunCount));
    }



    [Fact]
    public async Task ListRecentResultsAsync_when_a_part_was_skipped_or_is_not_the_callers_gives_it_no_totals()
    {
        _store.Recent.Add(Facts(Latest, LatestPart, RunStatus.Complete, Started) with { SkipReason = "window passed" });
        _store.Recent.Add(Facts(Earlier, EarlierPart, RunStatus.Complete, Started.AddDays(-7)));
        _caller.PersonId = Kim;

        var recent = await _service.ListRecentResultsAsync(CancellationToken.None);

        Assert.Equal([null, EarlierPart], recent.Select(row => row.SearchRunId));
        Assert.All(recent, row => Assert.Null(row.CheapestTotalAmount));
    }



    [Fact]
    public async Task ListRecentResultsAsync_when_the_callers_own_part_was_skipped_reads_no_totals_for_it()
    {
        _store.Recent.Add(Facts(Latest, LatestPart, RunStatus.Complete, Started) with { SkipReason = "window passed" });

        var recent = await _service.ListRecentResultsAsync(CancellationToken.None);

        Assert.Null(Assert.Single(recent).CheapestTotalAmount);
    }



    [Fact]
    public async Task ListRecentResultsAsync_when_the_caller_is_not_a_person_refuses()
    {
        _caller.PersonId = null;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListRecentResultsAsync(CancellationToken.None));

        Assert.Same(GeneralErrors.NotSignedIn, refused.Code);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new DashboardService(null!, _results, _source, _caller));
        Assert.Throws<ArgumentNullException>("results", () => new DashboardService(_store, null!, _source, _caller));
        Assert.Throws<ArgumentNullException>("source", () => new DashboardService(_store, _results, null!, _caller));
        Assert.Throws<ArgumentNullException>("caller", () => new DashboardService(_store, _results, _source, null!));
    }



    private static SearchRunFacts Facts(Guid runId, Guid partId, RunStatus outcome, DateTimeOffset startedUtc)
    {
        return new SearchRunFacts
        {
            SearchId = Mine,
            SearchName = "Winter week",
            NightCount = 7,
            AdultCount = 2,
            RunId = runId,
            SearchRunId = partId,
            RunStartedUtc = startedUtc,
            Outcome = outcome,
        };
    }



    private static DigestSearch Search()
    {
        return new DigestSearch
        {
            SearchId = Mine,
            Name = "Winter week",
            OwnerId = Pat,
            OwnerAddress = "pat@example.com",
            ExtraAddresses = [],
            RunStartedUtc = Started,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(28),
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = [],
            Levels = [Club],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts =
            [
                new DigestSearchResort(North, "NTH", "North Bay", ShortName: null, DriveMinutes: 20, WasLookedUp: true),
                new DigestSearchResort(South, "STH", "South Point", ShortName: null, DriveMinutes: 20, WasLookedUp: true),
            ],
        };
    }



    private static FoundRoom Room(byte number, Guid resortId, string name, decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = Stay,
            ResortId = resortId,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            RoomName = name,
            RoomResultId = new Guid([number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
            RoomCategoryCode = name.ToUpperInvariant(),
            TotalAmount = amount,
        };
    }
}
