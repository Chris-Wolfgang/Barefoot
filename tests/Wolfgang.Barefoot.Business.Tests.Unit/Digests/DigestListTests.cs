using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// The digest lists (DESIGN §9; Barefoot#107, Barefoot#110): every delivery for an Admin, a user's
/// own for "my digests", paged and newest first.
/// </summary>
public sealed class DigestListTests
{
    private static readonly Guid Pat = Guid.Parse("1f2e3d4c-5b6a-4978-8695-a4b3c2d1e0f9");

    private static readonly Guid Kim = Guid.Parse("2f2e3d4c-5b6a-4978-8695-a4b3c2d1e0f9");

    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid PatsDigest = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid KimsDigest = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();



    public DigestListTests()
    {
        _store.Hold(RunId, Delivery(PatsDigest, "pat@example.com"), Pat, Now.AddDays(-1));
        _store.Hold(RunId, Delivery(KimsDigest, "kim@example.com"), Kim, Now);
    }



    [Fact]
    public async Task ListAsync_when_the_caller_is_an_admin_gives_every_owners_digests_newest_first()
    {
        var list = new DigestList(_store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Admin] });

        var page = await list.ListAsync(new DigestFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal([KimsDigest, PatsDigest], page.Items.Select(item => item.Id));
        Assert.Equal(2, page.TotalCount);
    }



    [Fact]
    public async Task ListAsync_when_the_caller_is_not_an_admin_gives_their_own_digests_only()
    {
        var list = new DigestList(_store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] });

        var page = await list.ListAsync(new DigestFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal([PatsDigest], page.Items.Select(item => item.Id));
    }



    [Fact]
    public async Task ListMineAsync_when_the_caller_is_an_admin_gives_their_own_digests_only()
    {
        var list = new DigestList(_store, new TestCaller { PersonId = Kim, Roles = [AppRoles.Admin] });

        var page = await list.ListMineAsync(new DigestFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal([KimsDigest], page.Items.Select(item => item.Id));
        Assert.Equal(1, page.TotalCount);
    }



    [Fact]
    public async Task ListMineAsync_when_the_filter_is_set_passes_it_to_the_store()
    {
        // Each part of the filter excludes a digest the other part keeps: the sent one matches the
        // text, the spring one is undelivered. Only PatsDigest matches both, so dropping either part
        // on the way to the store lets one more digest through.
        var sentDigest = Guid.Parse("9da4b5c6-d7e8-4f90-8a1b-2c3d4e5f6071");
        var springDigest = Guid.Parse("aeb5c6d7-e8f9-4a01-9b2c-3d4e5f607182");
        _store.Hold(RunId, Delivery(sentDigest, "pat@example.com"), Pat, Now.AddDays(-2));
        _store.Hold(RunId, Delivery(springDigest, "pat@example.com") with { Subject = "Spring week: 2 matches from $3,900" }, Pat, Now.AddDays(-3));
        await _store.RecordSentAsync(sentDigest, Now, CancellationToken.None);
        var list = new DigestList(_store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] });

        var page = await list.ListMineAsync(new DigestFilter(UndeliveredOnly: true, Text: "winter"), new PageRequest(), CancellationToken.None);

        Assert.Equal([PatsDigest], page.Items.Select(item => item.Id));
        Assert.Equal(1, page.TotalCount);
    }



    [Fact]
    public async Task ListMineAsync_when_nobody_is_signed_in_refuses()
    {
        var list = new DigestList(_store, new TestCaller { Roles = [AppRoles.Admin] });

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => list.ListMineAsync(new DigestFilter(), new PageRequest(), CancellationToken.None));

        Assert.Same(GeneralErrors.NotSignedIn, refused.Code);
    }



    [Theory]
    [InlineData("subject", null)]
    [InlineData(null, "bm90LWEtY3Vyc29y")]
    public async Task ListAsync_when_the_page_is_malformed_refuses(string? sort, string? after)
    {
        var list = new DigestList(_store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Admin] });
        var page = new PageRequest(After: after, Sort: sort);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => list.ListAsync(new DigestFilter(), page, CancellationToken.None));
        var refusedMine = await Assert.ThrowsAsync<ErrorCodeException>(() => list.ListMineAsync(new DigestFilter(), page, CancellationToken.None));

        Assert.Same(PageErrors.Malformed, refused.Code);
        Assert.Same(PageErrors.Malformed, refusedMine.Code);
    }



    [Fact]
    public async Task ListAsync_when_an_argument_is_missing_throws()
    {
        var list = new DigestList(_store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] });

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => list.ListAsync(null!, new PageRequest(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => list.ListMineAsync(new DigestFilter(), null!, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_a_dependency_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new DigestList(null!, new TestCaller()));
        Assert.Throws<ArgumentNullException>("caller", () => new DigestList(_store, null!));
    }



    private static PendingDelivery Delivery(Guid id, string address)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182"),
            Address = address,
            Subject = "Winter week: 3 matches from $4,800",
            HtmlBody = "<p>From $4,800.</p>",
            TextBody = "From $4,800.",
        };
    }
}
