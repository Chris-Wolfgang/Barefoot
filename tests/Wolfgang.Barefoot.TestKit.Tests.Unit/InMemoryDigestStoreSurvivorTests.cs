using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDigestStoreSurvivorTests
{
    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid SearchId = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private readonly InMemoryDigestStore _store = new();



    [Fact]
    public async Task A_digest_for_a_search_outside_the_run_is_refused_with_the_sentence_the_real_store_gives()
    {
        var digest = new DigestToStore
        {
            RunId = RunId,
            SearchId = SearchId,
            CreatedUtc = new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero),
            Subject = "Winter week: from $6,142",
            HtmlBody = "<p>From $6,142.</p>",
            TextBody = "From $6,142.",
            Addresses = [new DigestAddress(UserId: null, "lee@example.com")],
        };

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => _store.StoreAsync(digest, CancellationToken.None));

        Assert.Equal($"The search {SearchId} is not part of the run {RunId}.", thrown.Message);
    }
}
