using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The reference-data store stores a resort's short name and drive time at the version it was read
/// at, and leaves the site's own facts alone (DESIGN §7; Barefoot#91). On SQLite.
/// </summary>
public sealed class ReferenceDataStoreResortChangeTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Gateway = Id(5);

    private static readonly Guid Cove = Id(12);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly WentOffline = new(2026, 10, 20);



    [Fact]
    public async Task ChangeResortAsync_when_the_version_matches_stores_both_values_and_answers_the_resort_as_an_Admin_reads_it()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var write = await new ReferenceDataStore(context).ChangeResortAsync(Cove, 1, new ResortEdit("Cove", 40), CancellationToken.None);

        Assert.Equal(ReferenceWriteOutcome.Done, write.Outcome);
        var resort = write.Value!;
        Assert.Equal(("Cove", 40, 2L), (resort.ShortName, resort.DriveMinutes, resort.Version));
        Assert.Equal(("RES2", "Example Cove Resort", "North Island"), (resort.Code, resort.Name, resort.Island));
        Assert.Equal("GGG", resort.GatewayAirportCode);
        Assert.Equal(WentOffline, resort.OfflineSince);
        Assert.Equal(1, resort.SearchCount);
    }



    [Fact]
    public async Task ChangeResortAsync_when_stored_changes_only_the_two_values()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            await new ReferenceDataStore(context).ChangeResortAsync(Cove, 1, new ResortEdit("Cove", 40), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var stored = await check.Resorts.SingleAsync(resort => resort.Id == Cove);
        Assert.Equal(("Cove", 40, 2L), (stored.ShortName, stored.DriveMinutes, stored.Version));
        Assert.Equal(("RES2", "Example Cove Resort", Brand.Sandals, "North Island", (Guid?)Gateway, Now), (stored.Code, stored.Name, stored.Brand, stored.Island, stored.GatewayAirportId, stored.FirstSeenUtc));
    }



    [Fact]
    public async Task ChangeResortAsync_when_there_is_no_such_resort_answers_not_found()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var write = await new ReferenceDataStore(context).ChangeResortAsync(Id(99), 1, new ResortEdit("Cove", 40), CancellationToken.None);

        Assert.Equal(new ReferenceWrite<Contracts.Catalog.ResortResponse>(ReferenceWriteOutcome.NotFound), write);
    }



    [Fact]
    public async Task ChangeResortAsync_when_the_version_is_old_answers_stale_and_changes_nothing()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            var write = await new ReferenceDataStore(context).ChangeResortAsync(Cove, 7, new ResortEdit("Cove", 40), CancellationToken.None);

            Assert.Equal(new ReferenceWrite<Contracts.Catalog.ResortResponse>(ReferenceWriteOutcome.Stale), write);
        }

        await using var check = database.NewContext();
        var stored = await check.Resorts.SingleAsync(resort => resort.Id == Cove);
        Assert.Equal((null, null, 1L), (stored.ShortName, stored.DriveMinutes, stored.Version));
    }



    [Fact]
    public async Task ChangeResortAsync_when_the_resort_changes_between_read_and_save_answers_stale()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new ReferenceDataStore(other).ChangeResortAsync(Cove, 1, new ResortEdit("Cove first", 30), CancellationToken.None);
            }
        );

        var write = await new ReferenceDataStore(overtaken).ChangeResortAsync(Cove, 1, new ResortEdit("Cove second", 45), CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(ReferenceWriteOutcome.Stale, write.Outcome);
        Assert.Null(write.Value);
        Assert.Equal("Cove first", (await check.Resorts.SingleAsync(resort => resort.Id == Cove)).ShortName);
    }



    [Fact]
    public async Task ChangeResortAsync_when_given_no_edit_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("edit", () => new ReferenceDataStore(context).ChangeResortAsync(Cove, 1, null!, CancellationToken.None));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add
        (
            new SearchMatrix
            {
                Id = Id(100),
                OwnerId = Owner,
                Name = "First",
                NormalizedName = SearchMatrix.NormalizeName("First"),
                Brand = Brand.Sandals,
                Status = SearchStatus.Active,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.Recurring,
                CreatedUtc = Now,
            }
        );
        seed.Airports.Add
        (
            new Airport
            {
                Id = Gateway,
                Code = "GGG",
                Name = "Example International",
                City = "Example City",
                Country = "Exampleland",
                IsGateway = true,
                FirstSeenUtc = Now,
            }
        );
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Cove,
                Code = "RES2",
                Name = "Example Cove Resort",
                Brand = Brand.Sandals,
                Island = "North Island",
                GatewayAirportId = Gateway,
                FirstSeenUtc = Now,
            }
        );
        seed.ResortSpans.AddRange
        (
            new ResortSpan { Id = Id(21), ResortId = Cove, EffDate = ResortSpan.OpenStart, EndDate = WentOffline.AddDays(-1), Status = ResortSpanStatus.Online },
            new ResortSpan { Id = Id(22), ResortId = Cove, EffDate = WentOffline, EndDate = ResortSpan.OpenEnd, Status = ResortSpanStatus.Offline }
        );
        seed.SearchResorts.Add(new SearchResort { Id = Id(200), SearchMatrixId = Id(100), ResortId = Cove });
        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
