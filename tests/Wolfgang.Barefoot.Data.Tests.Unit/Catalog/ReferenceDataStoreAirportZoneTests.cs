using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The reference-data store stores an airport's time zone at the version it was read at, and
/// leaves the site's own facts alone (DESIGN §7; Barefoot#92). On SQLite.
/// </summary>
public sealed class ReferenceDataStoreAirportZoneTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Field = Id(5);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ChangeAirportZoneAsync_when_the_version_matches_stores_the_zone_and_answers_the_airport_as_an_Admin_reads_it()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var write = await new ReferenceDataStore(context).ChangeAirportZoneAsync(Field, 1, "America/St_Vincent", CancellationToken.None);

        Assert.Equal
        (
            new ReferenceWrite<AirportResponse>
            (
                ReferenceWriteOutcome.Done,
                new AirportResponse(Field, "GGG", "Example International", "Example City", "America/St_Vincent", IsDeparture: true, IsGateway: false, Now, SearchCount: 1, Version: 2)
            ),
            write
        );
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_stored_changes_only_the_zone()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            await new ReferenceDataStore(context).ChangeAirportZoneAsync(Field, 1, "America/St_Vincent", CancellationToken.None);
        }

        await using var check = database.NewContext();
        var stored = await check.Airports.SingleAsync(airport => airport.Id == Field);
        Assert.Equal(("America/St_Vincent", 2L), (stored.TimeZoneId, stored.Version));
        Assert.Equal(("GGG", "Example International", "Example City", "Exampleland", true, false), (stored.Code, stored.Name, stored.City, stored.Country, stored.IsDeparture, stored.IsGateway));
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_there_is_no_such_airport_answers_not_found()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var write = await new ReferenceDataStore(context).ChangeAirportZoneAsync(Id(99), 1, "America/St_Vincent", CancellationToken.None);

        Assert.Equal(new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.NotFound), write);
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_the_version_is_old_answers_stale_and_changes_nothing()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            var write = await new ReferenceDataStore(context).ChangeAirportZoneAsync(Field, 7, "America/St_Vincent", CancellationToken.None);

            Assert.Equal(new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Stale), write);
        }

        await using var check = database.NewContext();
        var stored = await check.Airports.SingleAsync(airport => airport.Id == Field);
        Assert.Equal((null, 1L), (stored.TimeZoneId, stored.Version));
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_the_airport_changes_between_read_and_save_answers_stale()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new ReferenceDataStore(other).ChangeAirportZoneAsync(Field, 1, "America/Barbados", CancellationToken.None);
            }
        );

        var write = await new ReferenceDataStore(overtaken).ChangeAirportZoneAsync(Field, 1, "America/St_Vincent", CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Stale), write);
        Assert.Equal("America/Barbados", (await check.Airports.SingleAsync(airport => airport.Id == Field)).TimeZoneId);
    }



    [Fact]
    public async Task ChangeAirportZoneAsync_when_given_no_zone_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("timeZoneId", () => new ReferenceDataStore(context).ChangeAirportZoneAsync(Field, 1, null!, CancellationToken.None));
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
                Id = Field,
                Code = "GGG",
                Name = "Example International",
                City = "Example City",
                Country = "Exampleland",
                IsDeparture = true,
                FirstSeenUtc = Now,
            }
        );
        seed.SearchDepartureAirports.Add(new SearchDepartureAirport { Id = Id(200), SearchMatrixId = Id(100), AirportId = Field });
        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
