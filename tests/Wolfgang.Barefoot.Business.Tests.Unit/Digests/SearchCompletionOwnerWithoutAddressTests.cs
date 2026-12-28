using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A search whose owner has no sign-in address (always so in Local sign-in mode) is completed: its
/// digest goes to the extras alone, and the owner is told by an Open issue (Barefoot#889).
/// </summary>
public sealed class SearchCompletionOwnerWithoutAddressTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DigestLayout Layout = new("Example Trips", "for example resorts", MaxRoomsPerResort: 3);

    private readonly InMemoryDigestSource _source = new();

    private readonly InMemoryDigestStore _store = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly SearchCompletion _completion;



    public SearchCompletionOwnerWithoutAddressTests()
    {
        _completion = new SearchCompletion(_source, _store, new TestDigestLinks(), Layout, TestClock.At(Now), _issues);
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task CompleteAsync_when_the_owner_has_no_address_stores_the_digest_for_the_extras_only(string ownerAddress)
    {
        Hold(Search(ownerAddress) with { ExtraAddresses = ["sam@example.com"] });

        var answer = await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        var stored = Assert.Single(_store.Stored);
        Assert.Equal(new SearchRunResponse(SearchId, RunStatus.Complete), answer);
        Assert.Equal([new DigestAddress(UserId: null, "sam@example.com")], stored.Addresses);
        Assert.Equal(Now, stored.CreatedUtc);
        Assert.Equal(SearchRunStage.Aggregated, await _store.ReadStageAsync(RunId, SearchId, CancellationToken.None));
    }



    [Fact]
    public async Task CompleteAsync_when_the_owner_has_no_address_and_no_extras_stores_a_digest_with_no_delivery()
    {
        Hold(Search(string.Empty));

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Empty(Assert.Single(_store.Stored).Addresses);
        Assert.Equal(SearchRunStage.Aggregated, await _store.ReadStageAsync(RunId, SearchId, CancellationToken.None));
    }



    [Fact]
    public async Task CompleteAsync_when_the_owner_has_no_address_raises_the_issue_for_the_owner()
    {
        Hold(Search(string.Empty));

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal([RunIssues.OwnerWithoutAddress(Owner, SearchId, "Winter week", Now)], _issues.Open);
    }



    [Fact]
    public async Task CompleteAsync_when_the_owner_has_an_address_puts_the_issue_right()
    {
        await _issues.RaiseAsync(RunIssues.OwnerWithoutAddress(Owner, SearchId, "Winter week", Now.AddDays(-1)), CancellationToken.None);
        Hold(Search("lee@example.com"));

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Empty(_issues.Open);
        Assert.Equal([new DigestAddress(Owner, "lee@example.com")], Assert.Single(_store.Stored).Addresses);
    }



    [Fact]
    public async Task CompleteAsync_when_the_owner_has_an_address_leaves_other_searches_issues_open()
    {
        var other = Guid.Parse("40000000-0000-4000-8000-000000000009");
        await _issues.RaiseAsync(RunIssues.OwnerWithoutAddress(Owner, other, "Spring week", Now.AddDays(-1)), CancellationToken.None);
        Hold(Search("lee@example.com"));

        await _completion.CompleteAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal(other, Assert.Single(_issues.Open).TargetId);
    }



    [Fact]
    public void Constructor_when_the_issues_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>
        (
            "issues",
            () => new SearchCompletion(_source, _store, new TestDigestLinks(), Layout, TestClock.At(Now), null!)
        );
    }



    private void Hold(DigestSearch search)
    {
        _source.Hold(RunId, search);
        _source.HoldFound(RunId, SearchId, [Room()]);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(14, 14, 0, 0));
        _store.Hold(RunId, SearchId, SearchRunStage.Downloaded);
    }



    private static DigestSearch Search(string ownerAddress)
    {
        return new DigestSearch
        {
            SearchId = SearchId,
            Name = "Winter week",
            OwnerId = Owner,
            OwnerAddress = ownerAddress,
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



    private static FoundRoom Room()
    {
        return new FoundRoom
        {
            SearchItemId = Guid.Parse("20000000-0000-4000-8000-000000000001"),
            ResortId = North,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            RoomName = "Garden room",
            TotalAmount = 4800m,
        };
    }
}
