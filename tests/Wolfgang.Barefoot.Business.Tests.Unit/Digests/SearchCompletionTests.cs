using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class SearchCompletionTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid Earlier = Guid.Parse("60000000-0000-4000-8000-000000000002");

    private static readonly Guid SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DigestLayout Layout = new("Example Trips", "for example resorts", MaxRoomsPerResort: 3);

    private readonly InMemoryDigestSource _source = new();

    private readonly InMemoryDigestStore _store = new();

    private readonly SearchCompletion _completion;



    public SearchCompletionTests()
    {
        _completion = new SearchCompletion(_source, _store, new TestDigestLinks(), Layout, TestClock.At(Now), new InMemoryIssueStore());
    }



    [Fact]
    public async Task CompleteAsync_when_the_search_is_downloaded_stores_the_rendered_digest_for_each_recipient()
    {
        Hold(Search() with { ExtraAddresses = ["sam@example.com"] }, SearchRunStage.Downloaded);
        _source.HoldFound(RunId, SearchId, [Room(4800m)]);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(14, 14, 0, 0));

        var answer = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        var stored = Assert.Single(_store.Stored);
        Assert.Equal(new SearchRunResponse(SearchId, RunStatus.Complete), answer);
        Assert.Equal(RunId, stored.RunId);
        Assert.Equal(SearchId, stored.SearchId);
        Assert.Equal(Now, stored.CreatedUtc);
        Assert.Equal([new DigestAddress(Owner, "lee@example.com"), new DigestAddress(UserId: null, "sam@example.com")], stored.Addresses);
        Assert.Contains("$4,800", stored.Subject, StringComparison.Ordinal);
        Assert.Contains("Garden room", stored.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Garden room", stored.TextBody, StringComparison.Ordinal);
        Assert.Contains("Example Trips", stored.TextBody, StringComparison.Ordinal);
        Assert.Contains("14 of 14 room lookups completed.", stored.TextBody, StringComparison.Ordinal);
        Assert.Equal(SearchRunStage.Aggregated, await _store.ReadStageAsync(RunId, SearchId, CancellationToken.None));
    }



    [Fact]
    public async Task CompleteAsync_when_the_digest_is_built_dates_it_by_the_day_the_run_started()
    {
        Hold(Search(), SearchRunStage.Downloaded);
        _source.HoldFound(RunId, SearchId, [Room(4800m)]);

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Contains("Tuesday, November 3", Assert.Single(_store.Stored).TextBody, StringComparison.Ordinal);
    }



    [Fact]
    public async Task CompleteAsync_when_the_owner_has_a_time_zone_dates_the_digest_by_the_day_there()
    {
        Hold(Search() with { OwnerTimeZoneId = "Asia/Tokyo" }, SearchRunStage.Downloaded);
        _source.HoldFound(RunId, SearchId, [Room(4800m)]);

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Contains("Wednesday, November 4", Assert.Single(_store.Stored).TextBody, StringComparison.Ordinal);
    }



    [Fact]
    public async Task CompleteAsync_when_an_earlier_run_gave_the_search_a_digest_compares_the_price_with_it()
    {
        Hold(Search(), SearchRunStage.Downloaded);
        _source.HoldFound(RunId, SearchId, [Room(4800m)]);
        _source.HoldFound(Earlier, SearchId, [Room(5000m)]);
        _source.HoldPreviousRun(RunId, SearchId, Earlier);

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Contains("▼ $200", Assert.Single(_store.Stored).TextBody, StringComparison.Ordinal);
    }



    [Fact]
    public async Task CompleteAsync_when_no_earlier_run_is_named_compares_with_nothing()
    {
        Hold(Search(), SearchRunStage.Downloaded);
        _source.HoldFound(RunId, SearchId, [Room(4800m)]);
        _source.HoldFound(Earlier, SearchId, [Room(5000m)]);

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.DoesNotContain("▼", Assert.Single(_store.Stored).TextBody, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(14, 14, 3, 3, RunStatus.Complete)]
    [InlineData(14, 14, 2, 3, RunStatus.Incomplete)]
    [InlineData(1, 14, 0, 0, RunStatus.Incomplete)]
    [InlineData(0, 14, 0, 3, RunStatus.Failed)]
    public async Task CompleteAsync_when_lookups_are_done_in_part_answers_with_the_outcome_for_the_search
    (
        int roomsDone,
        int rooms,
        int flightsDone,
        int flights,
        RunStatus outcome
    )
    {
        Hold(Search(), SearchRunStage.Downloaded);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(roomsDone, rooms, flightsDone, flights));

        var answer = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal(outcome, answer.Outcome);
        Assert.Single(_store.Stored);
    }



    [Fact]
    public async Task CompleteAsync_when_lookups_of_the_search_still_wait_is_refused_and_stores_no_digest()
    {
        Hold(Search(), SearchRunStage.Exploded);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(11, 14, 0, 0) { WaitingCount = 2 });

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _completion.CompleteAsync(RunId, SearchId, CancellationToken.None));

        Assert.Same(RunErrors.SearchNotSettled, refused.Code);
        Assert.Contains("2 lookups waiting", refused.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Stored);
    }



    [Fact]
    public async Task CompleteAsync_when_the_search_has_a_digest_and_lookups_wait_again_still_answers()
    {
        Hold(Search(), SearchRunStage.Aggregated);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(11, 14, 0, 0) { WaitingCount = 3 });

        var answer = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal(new SearchRunResponse(SearchId, RunStatus.Incomplete), answer);
        Assert.Empty(_store.Stored);
    }



    [Theory]
    [InlineData(SearchRunStage.Aggregated)]
    [InlineData(SearchRunStage.Emailed)]
    public async Task CompleteAsync_when_the_search_already_has_a_digest_gives_the_same_answer_and_stores_nothing(SearchRunStage stage)
    {
        Hold(Search(), stage);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(13, 14, 0, 0));

        var answer = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal(new SearchRunResponse(SearchId, RunStatus.Incomplete), answer);
        Assert.Empty(_store.Stored);
    }



    [Fact]
    public async Task CompleteAsync_when_repeated_stores_one_digest_and_answers_alike()
    {
        Hold(Search(), SearchRunStage.Downloaded);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(14, 14, 0, 0));

        var first = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);
        var second = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Single(_store.Stored);
    }



    [Fact]
    public async Task CompleteAsync_when_the_run_left_the_search_out_stores_no_digest()
    {
        Hold(Search() with { SkipReason = "The check-in window has passed." }, SearchRunStage.Exploded);

        var answer = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal(RunStatus.Failed, answer.Outcome);
        Assert.Empty(_store.Stored);
    }



    [Fact]
    public async Task CompleteAsync_when_the_search_is_not_part_of_the_run_is_refused_as_not_found()
    {
        var unknown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _completion.CompleteAsync(RunId, SearchId, CancellationToken.None)
        );

        _store.Hold(RunId, SearchId, SearchRunStage.Downloaded);

        var unread = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _completion.CompleteAsync(RunId, SearchId, CancellationToken.None)
        );

        Assert.Same(RunErrors.SearchNotFound, unknown.Code);
        Assert.Same(RunErrors.SearchNotFound, unread.Code);
        Assert.Empty(_store.Stored);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        var links = new TestDigestLinks();
        var clock = TestClock.At(Now);
        var issues = new InMemoryIssueStore();

        Assert.Throws<ArgumentNullException>("source", () => new SearchCompletion(null!, _store, links, Layout, clock, issues));
        Assert.Throws<ArgumentNullException>("store", () => new SearchCompletion(_source, null!, links, Layout, clock, issues));
        Assert.Throws<ArgumentNullException>("links", () => new SearchCompletion(_source, _store, null!, Layout, clock, issues));
        Assert.Throws<ArgumentNullException>("layout", () => new SearchCompletion(_source, _store, links, null!, clock, issues));
        Assert.Throws<ArgumentNullException>("clock", () => new SearchCompletion(_source, _store, links, Layout, null!, issues));
    }



    private void Hold(DigestSearch search, SearchRunStage stage)
    {
        _source.Hold(RunId, search);
        _store.Hold(RunId, SearchId, stage);
    }



    private static DigestSearch Search()
    {
        return new DigestSearch
        {
            SearchId = SearchId,
            Name = "Winter week",
            OwnerId = Owner,
            OwnerAddress = "lee@example.com",
            ExtraAddresses = [],
            RunStartedUtc = new DateTimeOffset(2026, 11, 3, 23, 30, 0, TimeSpan.Zero),
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(28),
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = [],
            Levels = [],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts = [new DigestSearchResort(North, "NTH", "North Bay", ShortName: null, DriveMinutes: null, WasLookedUp: true)],
        };
    }



    private static FoundRoom Room(decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = Guid.Parse("20000000-0000-4000-8000-000000000001"),
            ResortId = North,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            RoomName = "Garden room",
            TotalAmount = amount,
        };
    }
}
