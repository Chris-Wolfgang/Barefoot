using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class DigestContentTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Stranger = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly Guid ToLee = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private readonly InMemoryDeliveryStore _store = new();

    private readonly DigestContent _content;



    public DigestContentTests()
    {
        _content = new DigestContent(_store);
        _store.Hold
        (
            RunId,
            new PendingDelivery
            {
                Id = ToLee,
                SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001"),
                Address = "lee@example.com",
                Subject = "Winter week",
                HtmlBody = "<p>From $4,800.</p>",
                TextBody = "From $4,800.",
            },
            Owner,
            new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero)
        );
    }



    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetAsync_when_the_caller_may_see_the_digest_gives_what_is_stored(bool asAdmin)
    {
        var visibility = asAdmin ? Visibility.EveryOwner : Visibility.OnlyOf(Owner);

        var content = await _content.GetAsync(ToLee, visibility, CancellationToken.None);

        Assert.Equal(new DigestContentResponse(ToLee, "Winter week", "<p>From $4,800.</p>", "From $4,800."), content);
    }



    [Fact]
    public async Task GetAsync_when_the_caller_may_not_see_the_digest_or_it_does_not_exist_is_refused_as_not_found()
    {
        var hidden = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _content.GetAsync(ToLee, Visibility.OnlyOf(Stranger), CancellationToken.None)
        );
        var missing = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _content.GetAsync(Stranger, Visibility.EveryOwner, CancellationToken.None)
        );

        Assert.Same(DigestErrors.NotFound, hidden.Code);
        Assert.Same(DigestErrors.NotFound, missing.Code);
    }



    [Fact]
    public void Constructor_when_the_store_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new DigestContent(null!));
    }
}
