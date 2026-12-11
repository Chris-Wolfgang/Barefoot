using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory Dashboard store answers what a test gave it and records who asked.
/// </summary>
public sealed class InMemoryDashboardStoreTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDashboardStore _store = new();



    [Fact]
    public async Task ReadStripAsync_when_nothing_was_given_answers_an_empty_strip_and_records_the_person()
    {
        var strip = await _store.ReadStripAsync(Pat, CancellationToken.None);

        Assert.Equal(new DashboardStrip(0, LastSearchedUtc: null, LastDigestUtc: null), strip);
        Assert.Equal(Pat, _store.LastPersonId);
    }



    [Fact]
    public async Task ReadLatestDigestAsync_when_a_digest_was_given_answers_it_and_records_the_person()
    {
        var digest = new SentDigest(Guid.NewGuid(), Guid.NewGuid(), Now);
        _store.LatestDigest = digest;

        Assert.Same(digest, await _store.ReadLatestDigestAsync(Pat, CancellationToken.None));
        Assert.Equal(Pat, _store.LastPersonId);
    }



    [Fact]
    public async Task ReadRecentAsync_when_given_a_run_count_answers_the_entries_of_that_many_runs()
    {
        var latest = Guid.NewGuid();
        var earlier = Guid.NewGuid();
        _store.Recent.Add(Facts(latest, "Spring week"));
        _store.Recent.Add(Facts(latest, "Winter week"));
        _store.Recent.Add(Facts(earlier, "Spring week"));

        var recent = await _store.ReadRecentAsync(Pat, runCount: 1, CancellationToken.None);

        Assert.Equal(["Spring week", "Winter week"], recent.Select(facts => facts.SearchName));
        Assert.Equal(1, _store.LastRunCount);
        Assert.Equal(Pat, _store.LastPersonId);
    }



    [Fact]
    public async Task ReadRecentAsync_when_given_a_negative_run_count_throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _store.ReadRecentAsync(Pat, runCount: -1, CancellationToken.None));
    }



    [Fact]
    public async Task ReadStripAsync_when_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadStripAsync(Pat, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadLatestDigestAsync(Pat, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadRecentAsync(Pat, 1, cancelled.Token));
    }



    private static SearchRunFacts Facts(Guid runId, string name)
    {
        return new SearchRunFacts
        {
            SearchId = Guid.NewGuid(),
            SearchName = name,
            NightCount = 7,
            AdultCount = 2,
            RunId = runId,
            SearchRunId = Guid.NewGuid(),
            RunStartedUtc = Now,
        };
    }
}
