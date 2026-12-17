using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The notices ask the store only for what they need: nothing at all when every search runs in
/// full, no deactivation when no window has passed, and one when one has.
/// </summary>
public sealed class RunNoticesStoreCallTests
{
    private static readonly Guid Mine = new(100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Bay = new(10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Gateway = new(20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private readonly Counting _store = new();



    public RunNoticesStoreCallTests()
    {
        _store.Inner.Hold(Mine, new SearchOwner(new Guid(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), "Mine"));
        _store.Inner.HoldResort(Bay, "Example Bay Resort");
    }



    [Fact]
    public async Task TellOwnersAsync_when_every_search_runs_in_full_asks_the_store_for_nothing()
    {
        await TellAsync(Search(bayOnline: true));

        Assert.Equal(0, _store.FactReads);
        Assert.Equal(0, _store.Deactivations);
    }



    [Fact]
    public async Task TellOwnersAsync_when_only_a_resort_is_offline_deactivates_nothing()
    {
        await TellAsync(Search(bayOnline: false));

        Assert.Equal(1, _store.FactReads);
        Assert.Equal(0, _store.Deactivations);
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_window_has_passed_deactivates_once()
    {
        await TellAsync(Search(bayOnline: true) with { Window = new OneTimeWindow(Today.AddDays(-30), Today.AddDays(-20)) });

        Assert.Equal(1, _store.Deactivations);
        Assert.Equal([Mine], _store.Inner.Deactivated);
    }



    private Task TellAsync(ActiveSearch search)
    {
        var plan = RunPlanner.Plan([search], Today, minimumLeadDays: 4);

        return new RunNotices(_store, new InMemoryIssueStore())
            .TellOwnersAsync([search], plan, new DateTimeOffset(2027, 3, 1, 23, 30, 0, TimeSpan.Zero), CancellationToken.None);
    }



    private static ActiveSearch Search(bool bayOnline)
    {
        return new ActiveSearch
        {
            SearchId = Mine,
            Resorts = [new ActiveSearchResort(Bay, Gateway, bayOnline)],
            Window = new OneTimeWindow(new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 10)),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    /// <summary>The in-memory store, counting the reads of facts and the deactivations asked of it.</summary>
    private sealed class Counting : IRunNoticeStore
    {
        public InMemoryRunNoticeStore Inner { get; } = new();

        public int FactReads { get; private set; }

        public int Deactivations { get; private set; }



        public Task<RunNoticeFacts> ReadFactsAsync
        (
            IReadOnlyCollection<Guid> searchIds,
            IReadOnlyCollection<Guid> resortIds,
            CancellationToken cancellationToken
        )
        {
            FactReads++;

            return Inner.ReadFactsAsync(searchIds, resortIds, cancellationToken);
        }



        public Task<IReadOnlyList<Guid>> ReadResortsBackOnlineAsync(CancellationToken cancellationToken)
        {
            return Inner.ReadResortsBackOnlineAsync(cancellationToken);
        }



        public Task<int> DeactivateAsync(IReadOnlyCollection<Guid> searchIds, CancellationToken cancellationToken)
        {
            Deactivations++;

            return Inner.DeactivateAsync(searchIds, cancellationToken);
        }
    }
}
