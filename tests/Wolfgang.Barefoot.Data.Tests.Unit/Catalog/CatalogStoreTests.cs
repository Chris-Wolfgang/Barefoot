using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The catalog as a refresh needs it (DESIGN §5 and §7; Barefoot#90), on SQLite: what it holds, and
/// one write that applies the changes of a snapshot and records the snapshot (ADR 0017 §5).
/// </summary>
public sealed class CatalogStoreTests
{
    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");

    private static readonly AirportSnapshotEntry Bravo = new("BBB", "Bravo Field", "Bravotown", null, "Exampleland");

    private static readonly ResortSnapshotEntry Cove = new("COV", "Sample Cove", Brand.Sandals, "Example Island", "AAA");

    private static readonly ResortSnapshotEntry Dune = new("DUN", "Sample Dune", Brand.Beaches, "Example Island", null);

    private static readonly DateTimeOffset Monday = new(2026, 3, 2, 23, 30, 0, TimeSpan.FromHours(-5));

    private static readonly DateOnly MondayUtcDate = new(2026, 3, 3);

    private static readonly DateTimeOffset Later = new(2026, 3, 10, 6, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly LaterDate = new(2026, 3, 10);



    [Fact]
    public async Task ReadAirportsAsync_when_nothing_is_stored_gives_nothing_and_so_does_ReadResortsAsync()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var store = new CatalogStore(context);

        Assert.Empty(await store.ReadAirportsAsync(CancellationToken.None));
        Assert.Empty(await store.ReadResortsAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ApplyAsync_when_airports_are_added_stores_them_as_departure_airports_first_seen_then()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Bravo, Alpha]));
        await using var context = database.NewContext();

        var stored = await context.Airports.OrderBy(airport => airport.Code).ToListAsync();

        Assert.Equal(["AAA", "BBB"], stored.Select(airport => airport.Code));
        var alpha = stored[0];
        Assert.NotEqual(Guid.Empty, alpha.Id);
        Assert.NotEqual(stored[1].Id, alpha.Id);
        Assert.Equal("Alpha Field", alpha.Name);
        Assert.Equal("Alphaville", alpha.City);
        Assert.Equal("AL", alpha.State);
        Assert.Equal("Exampleland", alpha.Country);
        Assert.Null(stored[1].State);
        Assert.Null(alpha.TimeZoneId);
        Assert.True(alpha.IsDeparture);
        Assert.False(alpha.IsGateway);
        Assert.Equal(Monday, alpha.FirstSeenUtc);
        Assert.Equal(1, alpha.Version);
    }



    [Fact]
    public async Task ReadAirportsAsync_when_airports_are_stored_gives_their_facts_in_code_order()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Bravo, Alpha]));
        await ApplyAsync(database, Airports(Later, deactivated: ["BBB"]));
        await using var context = database.NewContext();

        var held = await new CatalogStore(context).ReadAirportsAsync(CancellationToken.None);

        Assert.Equal
        (
            [new CatalogEntry<AirportSnapshotEntry>(Alpha, IsActive: true), new CatalogEntry<AirportSnapshotEntry>(Bravo, IsActive: false)],
            held
        );
    }



    [Fact]
    public async Task ApplyAsync_when_an_airport_is_updated_writes_its_facts_and_makes_it_a_departure_airport_again()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha, Bravo]));
        await ApplyAsync(database, Airports(Later, deactivated: ["AAA"]));
        var changed = new AirportSnapshotEntry("AAA", "Alpha International", "New Alphaville", null, "Otherland");

        await ApplyAsync(database, Airports(Later, updated: [changed]));

        await using var context = database.NewContext();
        var alpha = await context.Airports.SingleAsync(airport => airport.Code == "AAA");
        var bravo = await context.Airports.SingleAsync(airport => airport.Code == "BBB");
        Assert.Equal("Alpha International", alpha.Name);
        Assert.Equal("New Alphaville", alpha.City);
        Assert.Null(alpha.State);
        Assert.Equal("Otherland", alpha.Country);
        Assert.True(alpha.IsDeparture);
        Assert.Equal(Monday, alpha.FirstSeenUtc);
        Assert.Equal(3, alpha.Version);
        Assert.Equal(1, bravo.Version);
    }



    [Fact]
    public async Task ApplyAsync_when_an_airport_is_deactivated_keeps_the_row_and_its_facts()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha, Bravo]));

        await ApplyAsync(database, Airports(Later, deactivated: ["BBB"]));

        await using var context = database.NewContext();
        var bravo = await context.Airports.SingleAsync(airport => airport.Code == "BBB");
        var alpha = await context.Airports.SingleAsync(airport => airport.Code == "AAA");
        Assert.False(bravo.IsDeparture);
        Assert.Equal("Bravo Field", bravo.Name);
        Assert.Equal(2, bravo.Version);
        Assert.True(alpha.IsDeparture);
    }



    [Fact]
    public async Task ApplyAsync_when_airports_are_applied_records_the_snapshot()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha, Bravo]));

        await ApplyAsync
        (
            database,
            new CatalogChanges<AirportSnapshotEntry>(Later, [new("CCC", "C", "C", null, "C")], [Alpha], ["BBB"], 4, RefusalReason: null)
        );

        await using var context = database.NewContext();
        var rows = await context.CatalogRefreshes.ToListAsync();
        var row = Assert.Single(rows, refresh => refresh.ReceivedUtc == Later);
        Assert.Equal(2, rows.Count);
        Assert.NotEqual(Guid.Empty, row.Id);
        Assert.Equal(CatalogKind.Airports, row.Kind);
        Assert.Equal(1, row.AddedCount);
        Assert.Equal(1, row.UpdatedCount);
        Assert.Equal(1, row.DeactivatedCount);
        Assert.Equal(4, row.WarningCount);
        Assert.Null(row.RefusalReason);
    }



    [Fact]
    public async Task ApplyAsync_when_an_airport_snapshot_was_refused_records_the_reason_and_changes_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha]));

        await ApplyAsync
        (
            database,
            new CatalogChanges<AirportSnapshotEntry>(Later, [], [], [], 2, "The snapshot names no airports. Nothing was changed.")
        );

        await using var context = database.NewContext();
        var row = await context.CatalogRefreshes.SingleAsync(refresh => refresh.ReceivedUtc == Later);
        var alpha = await context.Airports.SingleAsync();
        Assert.Equal("The snapshot names no airports. Nothing was changed.", row.RefusalReason);
        Assert.Equal(2, row.WarningCount);
        Assert.Equal(0, row.AddedCount);
        Assert.Equal(0, row.UpdatedCount);
        Assert.Equal(0, row.DeactivatedCount);
        Assert.Equal("Alpha Field", alpha.Name);
        Assert.True(alpha.IsDeparture);
        Assert.Equal(1, alpha.Version);
    }



    [Fact]
    public async Task ApplyAsync_when_resorts_are_added_stores_them_online_from_an_open_start()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha, Bravo]));

        await ApplyAsync(database, Resorts(Monday, added: [Dune, Cove]));

        await using var context = database.NewContext();
        var cove = await context.Resorts.SingleAsync(resort => resort.Code == "COV");
        var dune = await context.Resorts.SingleAsync(resort => resort.Code == "DUN");
        var alpha = await context.Airports.SingleAsync(airport => airport.Code == "AAA");
        Assert.NotEqual(Guid.Empty, cove.Id);
        Assert.Equal("Sample Cove", cove.Name);
        Assert.Equal(Brand.Sandals, cove.Brand);
        Assert.Equal("Example Island", cove.Island);
        Assert.Equal(alpha.Id, cove.GatewayAirportId);
        Assert.Null(cove.ShortName);
        Assert.Null(cove.DriveMinutes);
        Assert.Equal(Monday, cove.FirstSeenUtc);
        Assert.Equal(1, cove.Version);
        Assert.Equal(Brand.Beaches, dune.Brand);
        Assert.Null(dune.GatewayAirportId);

        var span = Assert.Single(await SpansOfAsync(context, cove.Id));
        Assert.NotEqual(Guid.Empty, span.Id);
        Assert.Equal(ResortSpan.OpenStart, span.EffDate);
        Assert.Equal(ResortSpan.OpenEnd, span.EndDate);
        Assert.Equal(ResortSpanStatus.Online, span.Status);
        Assert.Single(await SpansOfAsync(context, dune.Id));
    }



    [Fact]
    public async Task ApplyAsync_when_resorts_are_applied_marks_the_airports_they_are_reached_through()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha, Bravo]));
        await ApplyAsync(database, Resorts(Monday, added: [Cove, Dune]));

        await using (var context = database.NewContext())
        {
            Assert.True((await context.Airports.SingleAsync(airport => airport.Code == "AAA")).IsGateway);
            Assert.False((await context.Airports.SingleAsync(airport => airport.Code == "BBB")).IsGateway);
        }

        await ApplyAsync(database, Resorts(Later, updated: [Cove with { GatewayAirportCode = "BBB" }]));

        await using (var context = database.NewContext())
        {
            Assert.False((await context.Airports.SingleAsync(airport => airport.Code == "AAA")).IsGateway);
            Assert.True((await context.Airports.SingleAsync(airport => airport.Code == "BBB")).IsGateway);
        }
    }



    [Fact]
    public async Task ApplyAsync_when_a_resort_names_a_gateway_the_catalog_does_not_hold_stores_none()
    {
        await using var database = await TestDatabase.CreateAsync();

        await ApplyAsync(database, Resorts(Monday, added: [Cove]));

        await using var context = database.NewContext();
        Assert.Null((await context.Resorts.SingleAsync()).GatewayAirportId);
        var held = Assert.Single(await new CatalogStore(context).ReadResortsAsync(CancellationToken.None));
        Assert.Equal(Cove with { GatewayAirportCode = null }, held.Facts);
    }



    [Fact]
    public async Task ReadResortsAsync_when_resorts_are_stored_gives_their_facts_in_code_order_with_the_gateway_code()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha]));
        await ApplyAsync(database, Resorts(Monday, added: [Dune, Cove]));
        await ApplyAsync(database, Resorts(Later, deactivated: ["DUN"]));
        await using var context = database.NewContext();

        var held = await new CatalogStore(context).ReadResortsAsync(CancellationToken.None);

        Assert.Equal
        (
            [new CatalogEntry<ResortSnapshotEntry>(Cove, IsActive: true), new CatalogEntry<ResortSnapshotEntry>(Dune, IsActive: false)],
            held
        );
    }



    [Fact]
    public async Task ApplyAsync_when_a_resort_is_deactivated_ends_its_span_the_day_before_and_opens_an_offline_one()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Resorts(Monday, added: [Cove, Dune]));

        await ApplyAsync(database, Resorts(Later, deactivated: ["COV"]));

        await using var context = database.NewContext();
        var cove = await context.Resorts.SingleAsync(resort => resort.Code == "COV");
        var dune = await context.Resorts.SingleAsync(resort => resort.Code == "DUN");
        var spans = await SpansOfAsync(context, cove.Id);
        Assert.Equal(2, spans.Count);
        Assert.Equal((ResortSpan.OpenStart, LaterDate.AddDays(-1), ResortSpanStatus.Online), (spans[0].EffDate, spans[0].EndDate, spans[0].Status));
        Assert.Equal((LaterDate, ResortSpan.OpenEnd, ResortSpanStatus.Offline), (spans[1].EffDate, spans[1].EndDate, spans[1].Status));
        Assert.NotEqual(spans[0].Id, spans[1].Id);
        Assert.Equal(1, cove.Version);
        Assert.Single(await SpansOfAsync(context, dune.Id));
    }



    [Fact]
    public async Task ApplyAsync_when_an_offline_resort_is_updated_brings_it_online_from_the_day_received_in_utc()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Resorts(new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), added: [Cove]));
        await ApplyAsync(database, Resorts(new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.Zero), deactivated: ["COV"]));

        await ApplyAsync(database, Resorts(Monday, updated: [Cove with { Name = "Sample Cove Resort" }]));

        await using var context = database.NewContext();
        var cove = await context.Resorts.SingleAsync();
        var spans = await SpansOfAsync(context, cove.Id);
        Assert.Equal("Sample Cove Resort", cove.Name);
        Assert.Equal(2, cove.Version);
        Assert.Equal(3, spans.Count);
        Assert.Equal((new DateOnly(2026, 2, 10), MondayUtcDate.AddDays(-1), ResortSpanStatus.Offline), (spans[1].EffDate, spans[1].EndDate, spans[1].Status));
        Assert.Equal((MondayUtcDate, ResortSpan.OpenEnd, ResortSpanStatus.Online), (spans[2].EffDate, spans[2].EndDate, spans[2].Status));
    }



    [Fact]
    public async Task ApplyAsync_when_an_online_resort_is_updated_writes_its_facts_and_leaves_its_span()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha]));
        await ApplyAsync(database, Resorts(Monday, added: [Cove]));
        var changed = new ResortSnapshotEntry("COV", "Sample Cove Resort", Brand.Beaches, "Other Island", null);

        await ApplyAsync(database, Resorts(Later, updated: [changed]));

        await using var context = database.NewContext();
        var cove = await context.Resorts.SingleAsync();
        Assert.Equal("Sample Cove Resort", cove.Name);
        Assert.Equal(Brand.Beaches, cove.Brand);
        Assert.Equal("Other Island", cove.Island);
        Assert.Null(cove.GatewayAirportId);
        Assert.Equal(Monday, cove.FirstSeenUtc);
        var span = Assert.Single(await SpansOfAsync(context, cove.Id));
        Assert.Equal(ResortSpan.OpenEnd, span.EndDate);
        Assert.Equal(ResortSpanStatus.Online, span.Status);
    }



    [Fact]
    public async Task ApplyAsync_when_a_resort_changes_status_twice_on_one_day_changes_the_span_that_began_that_day()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Resorts(Monday, added: [Cove]));
        await ApplyAsync(database, Resorts(Later, deactivated: ["COV"]));

        await ApplyAsync(database, Resorts(Later.AddHours(2), updated: [Cove]));

        await using var context = database.NewContext();
        var spans = await SpansOfAsync(context, (await context.Resorts.SingleAsync()).Id);
        Assert.Equal(2, spans.Count);
        Assert.Equal((LaterDate, ResortSpan.OpenEnd, ResortSpanStatus.Online), (spans[1].EffDate, spans[1].EndDate, spans[1].Status));
        Assert.Equal(LaterDate.AddDays(-1), spans[0].EndDate);
    }



    [Fact]
    public async Task ApplyAsync_when_a_resort_has_no_span_gives_it_one_from_an_open_start()
    {
        await using var database = await TestDatabase.CreateAsync();
        var resortId = Guid.Parse("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d");

        await using (var context = database.NewContext())
        {
            context.Resorts.Add(new Resort { Id = resortId, Code = "COV", Name = "Sample Cove", Brand = Brand.Sandals, Island = "Example Island" });
            await context.SaveChangesAsync();
        }

        await ApplyAsync(database, Resorts(Later, deactivated: ["COV"]));

        await using var read = database.NewContext();
        var span = Assert.Single(await SpansOfAsync(read, resortId));
        Assert.Equal((ResortSpan.OpenStart, ResortSpan.OpenEnd, ResortSpanStatus.Offline), (span.EffDate, span.EndDate, span.Status));
        Assert.False(Assert.Single(await new CatalogStore(read).ReadResortsAsync(CancellationToken.None)).IsActive);
    }



    [Fact]
    public async Task ApplyAsync_when_resorts_are_applied_records_the_snapshot()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Resorts(Monday, added: [Cove, Dune]));

        await ApplyAsync
        (
            database,
            new CatalogChanges<ResortSnapshotEntry>(Later, [Cove with { Code = "ELM" }], [Cove], ["DUN"], 3, RefusalReason: null)
        );

        await using var context = database.NewContext();
        var row = await context.CatalogRefreshes.SingleAsync(refresh => refresh.ReceivedUtc == Later);
        Assert.Equal(CatalogKind.Resorts, row.Kind);
        Assert.Equal(1, row.AddedCount);
        Assert.Equal(1, row.UpdatedCount);
        Assert.Equal(1, row.DeactivatedCount);
        Assert.Equal(3, row.WarningCount);
        Assert.Null(row.RefusalReason);
    }



    [Fact]
    public async Task ApplyAsync_when_a_resort_snapshot_was_refused_records_the_reason_and_changes_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha]));
        await ApplyAsync(database, Resorts(Monday, added: [Cove]));

        await using (var context = database.NewContext())
        {
            var alpha = await context.Airports.SingleAsync();
            alpha.IsGateway = false;
            await context.SaveChangesAsync();
        }

        await ApplyAsync
        (
            database,
            new CatalogChanges<ResortSnapshotEntry>(Later, [], [], [], 1, "The snapshot names no resorts. Nothing was changed.")
        );

        await using var read = database.NewContext();
        var row = await read.CatalogRefreshes.SingleAsync(refresh => refresh.ReceivedUtc == Later);
        Assert.Equal(CatalogKind.Resorts, row.Kind);
        Assert.Equal("The snapshot names no resorts. Nothing was changed.", row.RefusalReason);
        Assert.Equal(1, row.WarningCount);
        Assert.False((await read.Airports.SingleAsync()).IsGateway);
        Assert.Single(await read.ResortSpans.ToListAsync());
    }



    [Fact]
    public async Task ApplyAsync_when_the_write_fails_stores_neither_the_changes_nor_the_record()
    {
        await using var database = await TestDatabase.CreateAsync();
        await ApplyAsync(database, Airports(Monday, added: [Alpha]));

        await Assert.ThrowsAsync<DbUpdateException>
        (
            () => ApplyAsync(database, Airports(Later, added: [Bravo, Alpha]))
        );

        await using var context = database.NewContext();
        Assert.Single(await context.Airports.ToListAsync());
        Assert.Single(await context.CatalogRefreshes.ToListAsync());
    }



    [Fact]
    public async Task ApplyAsync_when_given_no_changes_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var store = new CatalogStore(context);

        var airports = await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => store.ApplyAsync((CatalogChanges<AirportSnapshotEntry>)null!, CancellationToken.None)
        );
        var resorts = await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => store.ApplyAsync((CatalogChanges<ResortSnapshotEntry>)null!, CancellationToken.None)
        );

        Assert.Equal("changes", airports.ParamName);
        Assert.Equal("changes", resorts.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_context_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => new CatalogStore(null!));

        Assert.Equal("context", thrown.ParamName);
    }



    private static CatalogChanges<AirportSnapshotEntry> Airports
    (
        DateTimeOffset receivedUtc,
        IReadOnlyList<AirportSnapshotEntry>? added = null,
        IReadOnlyList<AirportSnapshotEntry>? updated = null,
        IReadOnlyList<string>? deactivated = null
    )
    {
        return new CatalogChanges<AirportSnapshotEntry>(receivedUtc, added ?? [], updated ?? [], deactivated ?? [], 0, RefusalReason: null);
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



    private static async Task ApplyAsync(TestDatabase database, CatalogChanges<AirportSnapshotEntry> changes)
    {
        await using var context = database.NewContext();

        await new CatalogStore(context).ApplyAsync(changes, CancellationToken.None);
    }



    private static async Task ApplyAsync(TestDatabase database, CatalogChanges<ResortSnapshotEntry> changes)
    {
        await using var context = database.NewContext();

        await new CatalogStore(context).ApplyAsync(changes, CancellationToken.None);
    }



    private static async Task<List<ResortSpan>> SpansOfAsync(BarefootDbContext context, Guid resortId)
    {
        return await context
            .ResortSpans
            .Where(span => span.ResortId == resortId)
            .OrderBy(span => span.EffDate)
            .ToListAsync();
    }
}
