using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory Dashboard store answers each search's latest run from what a test gave it.
/// </summary>
public sealed class InMemoryDashboardStoreLatestTests
{
    private static readonly Guid Winter = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid Spring = Guid.Parse("40000000-0000-4000-8000-000000000011");

    private static readonly Guid Never = Guid.Parse("40000000-0000-4000-8000-000000000012");

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDashboardStore _store = new();



    [Fact]
    public async Task ReadLatestAsync_when_searches_ran_answers_the_first_entry_of_each_and_records_them()
    {
        var latestWinter = Facts(Winter, Now);
        var latestSpring = Facts(Spring, Now.AddDays(-1));
        _store.Recent.Add(latestWinter);
        _store.Recent.Add(latestSpring);
        _store.Recent.Add(Facts(Winter, Now.AddDays(-2)));
        Guid[] wanted = [Spring, Winter, Never];

        var latest = await _store.ReadLatestAsync(wanted, CancellationToken.None);

        Assert.Equal([latestWinter, latestSpring], latest);
        Assert.Same(wanted, _store.LastSearchIds);
    }



    [Fact]
    public async Task ReadLatestAsync_when_a_search_is_not_asked_for_leaves_it_out()
    {
        _store.Recent.Add(Facts(Winter, Now));

        Assert.Empty(await _store.ReadLatestAsync([Spring], CancellationToken.None));
    }



    [Fact]
    public async Task ReadLatestAsync_when_no_searches_are_given_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("searchIds", () => _store.ReadLatestAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task ReadLatestAsync_when_cancelled_throws_and_records_nothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.ReadLatestAsync([Winter], cancelled.Token));
        Assert.Null(_store.LastSearchIds);
    }



    private static SearchRunFacts Facts(Guid searchId, DateTimeOffset startedUtc)
    {
        return new SearchRunFacts
        {
            SearchId = searchId,
            SearchName = "Week",
            NightCount = 7,
            AdultCount = 2,
            RunId = Guid.NewGuid(),
            SearchRunId = Guid.NewGuid(),
            RunStartedUtc = startedUtc,
        };
    }
}
