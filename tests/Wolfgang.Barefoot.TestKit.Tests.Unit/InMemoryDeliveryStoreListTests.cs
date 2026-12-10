using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDeliveryStoreListTests
{
    private static readonly Guid Owner = Guid.Parse("bf26d7e8-f90a-4b1c-8c3d-4e5f60718293");

    private static readonly Guid Stranger = Guid.Parse("cf26d7e8-f90a-4b1c-8c3d-4e5f60718293");

    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid SearchId = Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182");

    private static readonly Guid OtherSearchId = Guid.Parse("be15c6d7-e8f9-4a0b-9b2c-3d4e5f607182");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();



    [Fact]
    public async Task ListAsync_when_no_filter_is_set_gives_the_seen_digests_newest_first_then_by_id()
    {
        await SeedAsync();

        var page = await _store.ListAsync(Visibility.OnlyOf(Owner), new DigestFilter(), Query(new PageRequest()), CancellationToken.None);

        Assert.Equal([Id(4), Id(2), Id(1), Id(3)], page.Items.Select(item => item.Id));
        Assert.Equal(4, page.TotalCount);
        Assert.Null(page.NextCursor);
        Assert.Equal(RunId, page.Items[0].RunId);
        Assert.Equal(DeliveryStatus.Sent, page.Items[3].Status);
        Assert.Equal(1, page.Items[3].AttemptCount);
        Assert.Equal(Now.AddDays(-2), page.Items[3].SentUtc);
        Assert.Equal(5, (await _store.ListAsync(Visibility.EveryOwner, new DigestFilter(), Query(new PageRequest()), CancellationToken.None)).TotalCount);
        Assert.Empty((await _store.ListAsync(Visibility.Nothing, new DigestFilter(), Query(new PageRequest()), CancellationToken.None)).Items);
    }



    [Fact]
    public async Task ListAsync_when_paged_walks_forward_and_back_through_ties()
    {
        await SeedAsync();
        var seen = Visibility.OnlyOf(Owner);
        var filter = new DigestFilter();

        var first = await _store.ListAsync(seen, filter, Query(new PageRequest(Size: 2)), CancellationToken.None);
        var second = await _store.ListAsync(seen, filter, Query(new PageRequest(After: first.NextCursor, Size: 2)), CancellationToken.None);
        var back = await _store.ListAsync(seen, filter, Query(new PageRequest(Before: second.PreviousCursor, Size: 2)), CancellationToken.None);
        var oldestFirst = await _store.ListAsync(seen, filter, Query(new PageRequest(Sort: "created", Size: 3)), CancellationToken.None);
        var rest = await _store.ListAsync(seen, filter, Query(new PageRequest(After: oldestFirst.NextCursor, Sort: "created", Size: 3)), CancellationToken.None);

        Assert.Equal([Id(4), Id(2)], first.Items.Select(item => item.Id));
        Assert.Equal([Id(1), Id(3)], second.Items.Select(item => item.Id));
        Assert.Equal(2, second.FirstItemIndex);
        Assert.Equal([Id(4), Id(2)], back.Items.Select(item => item.Id));
        Assert.Equal([Id(3), Id(1), Id(2)], oldestFirst.Items.Select(item => item.Id));
        Assert.Equal([Id(4)], rest.Items.Select(item => item.Id));
    }



    [Fact]
    public async Task ListAsync_when_a_filter_is_set_keeps_only_the_digests_it_matches()
    {
        await SeedAsync();
        var seen = Visibility.OnlyOf(Owner);
        var all = Query(new PageRequest());

        async Task<IEnumerable<Guid>> Listed(DigestFilter filter)
        {
            return (await _store.ListAsync(seen, filter, all, CancellationToken.None))
                .Items
                .Select(item => item.Id);
        }

        Assert.Equal([Id(4)], await Listed(new DigestFilter(SearchId: OtherSearchId)));
        Assert.Equal([Id(4), Id(2), Id(1)], await Listed(new DigestFilter(From: DateOnly.FromDateTime(Now.UtcDateTime.AddDays(-1)))));
        Assert.Equal([Id(2), Id(1), Id(3)], await Listed(new DigestFilter(To: DateOnly.FromDateTime(Now.UtcDateTime.AddDays(-1)))));
        Assert.Equal([Id(4), Id(2), Id(1)], await Listed(new DigestFilter(UndeliveredOnly: true)));
        Assert.Equal([Id(4)], await Listed(new DigestFilter(Text: " spring ")));
        Assert.Equal([Id(2)], await Listed(new DigestFilter(Text: "SAM@")));
        Assert.Equal([Id(4), Id(2), Id(1), Id(3)], await Listed(new DigestFilter(Text: " ")));
    }



    [Fact]
    public async Task ListAsync_when_an_argument_is_wrong_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await SeedAsync();
        var unreadable = new PageQuery
        (
            DigestLists.NewestFirst,
            25,
            new PageCursor
            {
                Sort = DigestLists.NewestFirst.Text,
                IsBefore = false,
                SortValue = "yesterday",
                RowId = Id(1),
                FirstItemIndex = 0,
                TotalCount = 4,
            }
        );

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => _store.ListAsync(Visibility.EveryOwner, null!, Query(new PageRequest()), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => _store.ListAsync(Visibility.EveryOwner, new DigestFilter(), null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListAsync(Visibility.EveryOwner, new DigestFilter(), Query(new PageRequest()), cancelled.Token));
        await Assert.ThrowsAsync<ArgumentException>("query", () => _store.ListAsync(Visibility.EveryOwner, new DigestFilter(), unreadable, CancellationToken.None));
    }



    private async Task SeedAsync()
    {
        _store.Hold(RunId, Delivery(Id(1), SearchId, "lee@example.com", "Winter week"), Owner, Now.AddDays(-1));
        _store.Hold(RunId, Delivery(Id(2), SearchId, "sam@example.com", "Winter week"), Owner, Now.AddDays(-1));
        _store.Hold(RunId, Delivery(Id(3), SearchId, "lee@example.com", "Winter week"), Owner, Now.AddDays(-2));
        _store.Hold(RunId, Delivery(Id(4), OtherSearchId, "lee@example.com", "Spring week"), Owner, Now);
        _store.Hold(RunId, Delivery(Id(5), Guid.NewGuid(), "kim@example.com", "Spring week"), Stranger, Now);
        await _store.RecordSentAsync(Id(3), Now.AddDays(-2), CancellationToken.None);
    }



    private static PageQuery Query(PageRequest request)
    {
        Assert.True(DigestLists.TryResolve(request, out var query));

        return query;
    }



    private static PendingDelivery Delivery(Guid id, Guid searchId, string address, string subject)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = searchId,
            Address = address,
            Subject = subject,
            HtmlBody = $"<p>To {address}</p>",
            TextBody = $"To {address}",
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
