using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A start the store does not create a run for (another start won the race, or the save failed)
/// tells no owner and makes no search inactive (#895).
/// </summary>
public sealed class RunStarterCreateFailureTests
{
    private static readonly Guid Passed = new(102, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Offline = new(103, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Bay = new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Gateway = new(10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private readonly InMemoryRunStore _store = new();

    private readonly InMemoryRunNoticeStore _names = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly RunStarter _starter;



    public RunStarterCreateFailureTests()
    {
        _starter = new RunStarter
        (
            _store,
            new InMemorySettings(),
            TestClock.At(Now),
            new RunNotices(_names, _issues)
        );
    }



    [Fact]
    public async Task StartAsync_when_the_store_does_not_create_the_run_tells_nobody_and_deactivates_nothing()
    {
        var failure = new InvalidOperationException("Another run is in progress.");
        var owner = new Guid(900, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        _names.Hold(Passed, new SearchOwner(owner, "Last autumn"));
        _names.Hold(Offline, new SearchOwner(owner, "Bay week"));
        _names.HoldResort(Bay, "Example Bay Resort");
        _store.Hold(Search(Passed, new OneTimeWindow(Today.AddDays(-9), Today.AddDays(3)), isOnline: true));
        _store.Hold(Search(Offline, new OneTimeWindow(Today.AddDays(9), Today.AddDays(9)), isOnline: false));
        _store.CreateFailure = failure;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => _starter.StartAsync(new StartRunRequest("schedule"), CancellationToken.None)
        );

        Assert.Same(failure, thrown);
        Assert.Empty(_issues.Raised);
        Assert.Empty(_names.Deactivated);
    }



    private static ActiveSearch Search(Guid id, OneTimeWindow window, bool isOnline)
    {
        return new ActiveSearch
        {
            SearchId = id,
            Resorts = [new ActiveSearchResort(Bay, Gateway, isOnline)],
            Window = window,
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }
}
