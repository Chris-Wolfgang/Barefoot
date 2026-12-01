using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDigestStoreTests
{
    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Mine = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Theirs = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDigestStore _store = new();



    [Fact]
    public async Task ReadStageAsync_when_the_search_is_held_gives_its_stage_and_nothing_otherwise()
    {
        _store.Hold(RunId, Mine, SearchRunStage.Downloaded);

        Assert.Equal(SearchRunStage.Downloaded, await _store.ReadStageAsync(RunId, Mine, CancellationToken.None));
        Assert.Null(await _store.ReadStageAsync(RunId, Theirs, CancellationToken.None));
        Assert.Null(await _store.ReadStageAsync(Mine, Mine, CancellationToken.None));
    }



    [Fact]
    public async Task StoreAsync_when_the_search_has_no_digest_keeps_it_and_moves_the_search_to_aggregated()
    {
        _store.Hold(RunId, Mine, SearchRunStage.Downloaded);
        var digest = Digest();

        Assert.True(await _store.StoreAsync(digest, CancellationToken.None));
        Assert.Same(digest, Assert.Single(_store.Stored));
        Assert.Equal(SearchRunStage.Aggregated, await _store.ReadStageAsync(RunId, Mine, CancellationToken.None));
    }



    [Theory]
    [InlineData(SearchRunStage.Aggregated)]
    [InlineData(SearchRunStage.Emailed)]
    public async Task StoreAsync_when_the_search_already_has_a_digest_stores_no_second_one(SearchRunStage stage)
    {
        _store.Hold(RunId, Mine, stage);

        Assert.False(await _store.StoreAsync(Digest(), CancellationToken.None));
        Assert.Empty(_store.Stored);
        Assert.Equal(stage, await _store.ReadStageAsync(RunId, Mine, CancellationToken.None));
    }



    [Fact]
    public async Task StoreAsync_when_called_twice_keeps_the_first_digest()
    {
        _store.Hold(RunId, Mine, SearchRunStage.Exploded);
        var first = Digest();

        await _store.StoreAsync(first, CancellationToken.None);

        Assert.False(await _store.StoreAsync(Digest() with { Subject = "Another" }, CancellationToken.None));
        Assert.Same(first, Assert.Single(_store.Stored));
    }



    [Fact]
    public async Task StoreAsync_when_the_search_is_not_part_of_the_run_throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _store.StoreAsync(Digest(), CancellationToken.None));
    }



    [Fact]
    public async Task StoreAsync_when_the_digest_is_null_or_a_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("digest", () => _store.StoreAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.StoreAsync(Digest(), cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadStageAsync(RunId, Mine, cancelled.Token));
    }



    private static DigestToStore Digest()
    {
        return new DigestToStore
        {
            RunId = RunId,
            SearchId = Mine,
            CreatedUtc = Now,
            Subject = "Winter week: from $6,142",
            HtmlBody = "<p>From $6,142.</p>",
            TextBody = "From $6,142.",
            Addresses = [new DigestAddress(UserId: null, "lee@example.com")],
        };
    }
}
