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
/// A cursor of a digest list belongs to the list and the filter it was issued under (Barefoot#133).
/// </summary>
public sealed class DigestListCursorFilterTests
{
    private static readonly Guid Pat = Guid.Parse("1f2e3d4c-5b6a-4978-8695-a4b3c2d1e0f9");

    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DigestFilter Narrowed = new(Text: "Winter");

    private readonly DigestList _list;



    public DigestListCursorFilterTests()
    {
        var store = new InMemoryDeliveryStore();

        store.Hold(RunId, Delivery(Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f")), Pat, Now.AddDays(-1));
        store.Hold(RunId, Delivery(Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60")), Pat, Now);
        _list = new DigestList(store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Admin] });
    }



    public static TheoryData<DigestFilter> OtherFilters => new()
    {
        new DigestFilter(),
        new DigestFilter(Text: "Summer"),
        new DigestFilter(Text: "Winter", From: new DateOnly(2026, 11, 1)),
        new DigestFilter(Text: "Winter", To: new DateOnly(2026, 11, 30)),
        new DigestFilter(Text: "Winter", UndeliveredOnly: true),
        new DigestFilter(Text: "Winter", Status: DeliveryStatus.Sent),
        new DigestFilter(Text: "Winter", SearchId: Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182")),
        new DigestFilter(Text: "Winter", RunId: RunId),
        new DigestFilter(Text: "Winter", OwnerId: Pat),
        new DigestFilter(Text: "Winter", Address: "pat@example.com"),
    };



    [Fact]
    public async Task ListAsync_when_the_cursor_has_the_same_filter_accepts_it()
    {
        var first = await _list.ListAsync(Narrowed, new PageRequest(Size: 1), CancellationToken.None);

        var second = await _list.ListAsync(Narrowed, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
        Assert.Equal(2, second.TotalCount);
    }



    [Theory]
    [MemberData(nameof(OtherFilters))]
    public async Task ListAsync_when_the_cursor_has_another_filter_refuses_it(DigestFilter other)
    {
        var first = await _list.ListAsync(Narrowed, new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _list.ListAsync(other, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task ListMineAsync_when_the_cursor_is_from_every_digest_refuses_it()
    {
        var first = await _list.ListAsync(Narrowed, new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _list.ListMineAsync(Narrowed, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task ListMineAsync_when_the_cursor_is_from_my_digests_accepts_it()
    {
        var first = await _list.ListMineAsync(Narrowed, new PageRequest(Size: 1), CancellationToken.None);

        var second = await _list.ListMineAsync(Narrowed, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
    }



    [Fact]
    public void TryResolve_when_no_filters_are_given_refuses_a_cursor_with_filters()
    {
        var cursor = new PageCursor
        {
            Sort = "-created",
            IsBefore = false,
            SortValue = Now.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            RowId = Guid.Empty,
            FirstItemIndex = 1,
            TotalCount = 2,
            Filter = PageFilter.Of("every"),
        };

        Assert.False(DigestLists.TryResolve(new PageRequest(After: cursor.Encode()), out _));
        Assert.True(DigestLists.TryResolve(new PageRequest(After: cursor.Encode()), PageFilter.Of("every"), out _));
    }



    private static PendingDelivery Delivery(Guid id)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182"),
            Address = "pat@example.com",
            Subject = "Winter week: 3 matches from $4,800",
            HtmlBody = "<p>From $4,800.</p>",
            TextBody = "From $4,800.",
        };
    }
}
