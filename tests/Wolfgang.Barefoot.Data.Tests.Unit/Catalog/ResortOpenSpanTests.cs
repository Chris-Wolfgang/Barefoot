using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// A resort has one open span (Barefoot#901), on SQLite: two resort snapshots that overlap cannot give
/// it a second one, and should a row written earlier have done so, the catalog still refreshes and
/// lists.
/// </summary>
public sealed class ResortOpenSpanTests
{
    private static readonly ResortSnapshotEntry Cove = new("COV", "Sample Cove", Brand.Sandals, "Example Island", null);

    private static readonly DateTimeOffset Monday = new(2026, 3, 2, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Later = new(2026, 3, 10, 6, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly LaterDate = new(2026, 3, 10);

    private static readonly DateOnly Earlier = new(2026, 2, 1);



    [Fact]
    public async Task ApplyAsync_when_another_snapshot_ends_the_same_open_span_first_fails_and_stores_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Resorts(Monday, added: [Cove]));
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile => await ApplyAsync(meanwhile, Resorts(Later, deactivated: ["COV"]))
        );

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>
        (
            () => new CatalogStore(overtaken).ApplyAsync(Resorts(Later, deactivated: ["COV"]), CancellationToken.None)
        );

        await using var check = database.NewContext();
        var spans = await check
            .ResortSpans
            .OrderBy(span => span.EffDate)
            .ToListAsync();
        Assert.Equal
        (
            [(ResortSpan.OpenStart, LaterDate.AddDays(-1), ResortSpanStatus.Online), (LaterDate, ResortSpan.OpenEnd, ResortSpanStatus.Offline)],
            spans.Select(span => (span.EffDate, span.EndDate, span.Status))
        );
        Assert.Equal(2, await check.CatalogRefreshes.CountAsync());
    }



    [Fact]
    public async Task ApplyAsync_when_another_snapshot_ends_the_span_this_one_changes_in_place_fails_and_leaves_one_open_span()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Resorts(Monday, added: [Cove]));
        await ApplyAsync(database, Resorts(Later, deactivated: ["COV"]));
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile => await ApplyAsync(meanwhile, Resorts(Later.AddDays(1), updated: [Cove]))
        );

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>
        (
            () => new CatalogStore(overtaken).ApplyAsync(Resorts(Later, updated: [Cove]), CancellationToken.None)
        );

        await using var check = database.NewContext();
        var spans = await check
            .ResortSpans
            .OrderBy(span => span.EffDate)
            .ToListAsync();
        Assert.Equal
        (
            [
                (ResortSpan.OpenStart, LaterDate.AddDays(-1), ResortSpanStatus.Online),
                (LaterDate, LaterDate, ResortSpanStatus.Offline),
                (LaterDate.AddDays(1), ResortSpan.OpenEnd, ResortSpanStatus.Online),
            ],
            spans.Select(span => (span.EffDate, span.EndDate, span.Status))
        );
    }



    [Fact]
    public async Task ApplyAsync_when_a_resort_already_has_two_open_spans_changes_the_one_that_began_last()
    {
        await using var database = await TestDatabase.CreateAsync();
        var resortId = await WithTwoOpenSpansAsync(database);

        await ApplyAsync(database, Resorts(Later, updated: [Cove]));

        await using var check = database.NewContext();
        var spans = await check
            .ResortSpans
            .Where(span => span.ResortId == resortId)
            .OrderBy(span => span.EffDate)
            .ToListAsync();
        Assert.Equal
        (
            [
                (ResortSpan.OpenStart, ResortSpan.OpenEnd, ResortSpanStatus.Online),
                (Earlier, LaterDate.AddDays(-1), ResortSpanStatus.Offline),
                (LaterDate, ResortSpan.OpenEnd, ResortSpanStatus.Online),
            ],
            spans.Select(span => (span.EffDate, span.EndDate, span.Status))
        );
    }



    [Fact]
    public async Task ListResortsAsync_when_a_resort_already_has_two_open_spans_shows_it_by_the_one_that_began_last()
    {
        await using var database = await TestDatabase.CreateAsync();
        await WithTwoOpenSpansAsync(database);
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListResortsAsync(find: null, Query(), withSearchCounts: false, CancellationToken.None);

        var resort = Assert.Single(page.Items);
        Assert.Equal(Earlier, resort.OfflineSince);
    }



    /// <summary>
    /// Stores Cove online from the open start, then adds the second open span a race left before
    /// Barefoot#901: offline from <see cref="Earlier"/>.
    /// </summary>
    private static async Task<Guid> WithTwoOpenSpansAsync(TestDatabase database)
    {
        await ApplyAsync(database, Resorts(Monday, added: [Cove]));
        await using var context = database.NewContext();
        var resort = await context.Resorts.SingleAsync();
        context.ResortSpans.Add
        (
            new ResortSpan
            {
                Id = Guid.NewGuid(),
                ResortId = resort.Id,
                EffDate = Earlier,
                Status = ResortSpanStatus.Offline,
            }
        );
        await context.SaveChangesAsync();

        return resort.Id;
    }



    private static CatalogChanges<ResortSnapshotEntry> Resorts
    (
        DateTimeOffset receivedUtc,
        IReadOnlyList<ResortSnapshotEntry>? added = null,
        IReadOnlyList<ResortSnapshotEntry>? updated = null,
        IReadOnlyList<string>? deactivated = null
    )
    {
        return new CatalogChanges<ResortSnapshotEntry>(receivedUtc, added ?? [], updated ?? [], deactivated ?? [], 0, RefusalReason: null);
    }



    private static async Task ApplyAsync(TestDatabase database, CatalogChanges<ResortSnapshotEntry> changes)
    {
        await using var context = database.NewContext();

        await new CatalogStore(context).ApplyAsync(changes, CancellationToken.None);
    }



    private static PageQuery Query()
    {
        var request = new PageRequest(After: null, Before: null, Sort: null, Size: 10);

        Assert.True(PageQuery.TryResolve(request, ReferenceLists.ResortFields, ReferenceLists.ByCode, out var query));

        return query!;
    }
}
