using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The delivery store lists the stored digests a caller may see, paged and newest first, narrowed
/// by search, day, text and delivery (ADR 0006 §5). On SQLite.
/// </summary>
public sealed class DeliveryStoreListTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Stranger = Id(2);

    private static readonly Guid Winter = Id(10);

    private static readonly Guid Spring = Id(11);

    private static readonly Guid Foreign = Id(12);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid WinterPart = Id(50);

    private static readonly Guid SpringPart = Id(51);

    private static readonly Guid ForeignPart = Id(52);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ListAsync_when_no_filter_is_set_gives_the_seen_digests_newest_first_then_by_id()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);

        var page = await store.ListAsync(Visibility.OnlyOf(Owner), new DigestFilter(), Query(new PageRequest()), CancellationToken.None);

        Assert.Equal([Id(64), Id(62), Id(61), Id(63)], page.Items.Select(item => item.Id));
        Assert.Equal(4, page.TotalCount);
        Assert.Null(page.NextCursor);
        Assert.Null(page.PreviousCursor);
        Assert.Equal
        (
            new DigestDeliveryResponse
            (
                Id(63),
                Winter,
                RunId,
                "lee@example.com",
                "Winter week: 3 matches",
                DeliveryStatus.Sent,
                AttemptCount: 1,
                Now.AddDays(-2),
                Now.AddDays(-2)
            ),
            page.Items[3]
        );
        Assert.Equal(5, (await store.ListAsync(Visibility.EveryOwner, new DigestFilter(), Query(new PageRequest()), CancellationToken.None)).TotalCount);
        Assert.Empty((await store.ListAsync(Visibility.Nothing, new DigestFilter(), Query(new PageRequest()), CancellationToken.None)).Items);
    }



    [Fact]
    public async Task ListAsync_when_paged_walks_forward_and_back_through_digests_stored_at_the_same_instant()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);
        var seen = Visibility.OnlyOf(Owner);
        var filter = new DigestFilter();

        var first = await store.ListAsync(seen, filter, Query(new PageRequest(Size: 2)), CancellationToken.None);
        var second = await store.ListAsync(seen, filter, Query(new PageRequest(After: first.NextCursor, Size: 2)), CancellationToken.None);
        var back = await store.ListAsync(seen, filter, Query(new PageRequest(Before: second.PreviousCursor, Size: 2)), CancellationToken.None);
        var oldestFirst = await store.ListAsync(seen, filter, Query(new PageRequest(Sort: "created", Size: 3)), CancellationToken.None);
        var rest = await store.ListAsync(seen, filter, Query(new PageRequest(After: oldestFirst.NextCursor, Sort: "created", Size: 3)), CancellationToken.None);

        Assert.Equal([Id(64), Id(62)], first.Items.Select(item => item.Id));
        Assert.Equal([Id(61), Id(63)], second.Items.Select(item => item.Id));
        Assert.Equal(2, second.FirstItemIndex);
        Assert.Equal(4, second.TotalCount);
        Assert.Null(second.NextCursor);
        Assert.Equal([Id(64), Id(62)], back.Items.Select(item => item.Id));
        Assert.Equal([Id(63), Id(61), Id(62)], oldestFirst.Items.Select(item => item.Id));
        Assert.Equal([Id(64)], rest.Items.Select(item => item.Id));
    }



    [Fact]
    public async Task ListAsync_when_a_filter_is_set_keeps_only_the_digests_it_matches()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);
        var yesterday = DateOnly.FromDateTime(Now.UtcDateTime.AddDays(-1));

        async Task<IEnumerable<Guid>> Listed(DigestFilter filter)
        {
            return (await store.ListAsync(Visibility.OnlyOf(Owner), filter, Query(new PageRequest()), CancellationToken.None))
                .Items
                .Select(item => item.Id);
        }

        Assert.Equal([Id(64)], await Listed(new DigestFilter(SearchId: Spring)));
        Assert.Equal([Id(64), Id(62), Id(61)], await Listed(new DigestFilter(From: yesterday)));
        Assert.Equal([Id(62), Id(61), Id(63)], await Listed(new DigestFilter(To: yesterday)));
        Assert.Equal([Id(62), Id(61)], await Listed(new DigestFilter(From: yesterday, To: yesterday)));
        Assert.Equal([Id(64), Id(62), Id(61), Id(63)], await Listed(new DigestFilter(To: DateOnly.MaxValue)));
        Assert.Equal([Id(64), Id(62), Id(61)], await Listed(new DigestFilter(UndeliveredOnly: true)));
        Assert.Equal([Id(64)], await Listed(new DigestFilter(Text: " spring ")));
        Assert.Equal([Id(62)], await Listed(new DigestFilter(Text: "SAM@")));
        Assert.Equal([Id(64), Id(62), Id(61), Id(63)], await Listed(new DigestFilter(Text: " ")));
    }



    [Fact]
    public async Task ListAsync_when_a_digest_is_stored_at_midnight_counts_it_on_the_day_that_starts()
    {
        await using var database = await SeededAsync();
        var today = DateOnly.FromDateTime(Now.UtcDateTime);
        var midnight = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        await using (var seed = database.NewContext())
        {
            seed.DigestDeliveries.Add(Delivery(Id(66), SpringPart, "lee@example.com", "Spring week: 1 match", DeliveryStatus.Pending, midnight));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var store = new DeliveryStore(context);
        var all = Query(new PageRequest());

        var fromToday = await store.ListAsync(Visibility.OnlyOf(Owner), new DigestFilter(From: today), all, CancellationToken.None);
        var toYesterday = await store.ListAsync(Visibility.OnlyOf(Owner), new DigestFilter(To: today.AddDays(-1)), all, CancellationToken.None);

        Assert.Equal([Id(64), Id(66)], fromToday.Items.Select(item => item.Id));
        Assert.Equal([Id(62), Id(61), Id(63)], toYesterday.Items.Select(item => item.Id));
    }



    [Fact]
    public async Task ListAsync_when_an_argument_is_wrong_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);
        var unreadable = new PageQuery
        (
            DigestLists.NewestFirst,
            25,
            new PageCursor
            {
                Sort = DigestLists.NewestFirst.Text,
                IsBefore = false,
                SortValue = "yesterday",
                RowId = Id(61),
                FirstItemIndex = 0,
                TotalCount = 4,
            }
        );

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => store.ListAsync(Visibility.EveryOwner, null!, Query(new PageRequest()), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => store.ListAsync(Visibility.EveryOwner, new DigestFilter(), null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>("query", () => store.ListAsync(Visibility.EveryOwner, new DigestFilter(), unreadable, CancellationToken.None));
    }



    private static PageQuery Query(PageRequest request)
    {
        Assert.True(DigestLists.TryResolve(request, out var query));

        return query;
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Lee Example", Email = "lee@example.com", LastSeenUtc = Now });
        seed.AppUsers.Add(new AppUser { Oid = Stranger, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Winter, "Winter"), Search(Spring, "Spring"), Search(Foreign, "Foreign", Stranger));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now });
        seed.MatrixRuns.AddRange
        (
            Part(WinterPart, Winter),
            Part(SpringPart, Spring),
            Part(ForeignPart, Foreign)
        );
        seed.DigestDeliveries.AddRange
        (
            Delivery(Id(61), WinterPart, "lee@example.com", "Winter week: 3 matches", DeliveryStatus.Pending, Now.AddDays(-1)),
            Delivery(Id(62), WinterPart, "sam@example.com", "Winter week: 3 matches", DeliveryStatus.Failed, Now.AddDays(-1)),
            Delivery(Id(63), WinterPart, "lee@example.com", "Winter week: 3 matches", DeliveryStatus.Sent, Now.AddDays(-2)),
            Delivery(Id(64), SpringPart, "lee@example.com", "Spring week: 1 match", DeliveryStatus.Pending, Now),
            Delivery(Id(65), ForeignPart, "kim@example.com", "Spring week: 1 match", DeliveryStatus.Sent, Now)
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static DigestDelivery Delivery
    (
        Guid id,
        Guid partId,
        string address,
        string subject,
        DeliveryStatus status,
        DateTimeOffset createdUtc
    )
    {
        return new DigestDelivery
        {
            Id = id,
            MatrixRunId = partId,
            RecipientAddress = address,
            Subject = subject,
            HtmlBody = $"<p>To {address}</p>",
            TextBody = $"To {address}",
            Status = status,
            AttemptCount = status == DeliveryStatus.Pending ? 0 : 1,
            SentUtc = status == DeliveryStatus.Sent ? createdUtc : null,
            CreatedUtc = createdUtc,
        };
    }



    private static MatrixRun Part(Guid id, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = RunId,
            SearchMatrixId = searchId,
            FirstCheckIn = new DateOnly(2027, 1, 9),
            LastCheckIn = new DateOnly(2027, 1, 9),
            Stage = SearchRunStage.Aggregated,
        };
    }



    private static SearchMatrix Search(Guid id, string name, Guid? ownerId = null)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId ?? Owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
