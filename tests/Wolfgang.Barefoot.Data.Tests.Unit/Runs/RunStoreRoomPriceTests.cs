using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The room a round trip's total includes is priced from one room lookup: of two lookups of the
/// same resort, the one with the lower id, and of two rooms of the same category in it, the
/// cheaper (DESIGN §6). On SQLite.
/// </summary>
public sealed class RunStoreRoomPriceTests
{
    private const string Hash = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";

    private static readonly Guid Owner = Id(1);

    private static readonly Guid Search = Id(10);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid FlightSetId = Id(50);

    private static readonly Guid Attempt = Id(60);

    private static readonly Guid Part = Id(70);

    private static readonly Guid LowerRequest = Id(80);

    private static readonly Guid HigherRequest = Id(81);

    private static readonly DateTimeOffset Leased = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateOnly Depart = new(2027, 1, 9);



    [Fact]
    public async Task StoreFlightsAsync_when_two_lookups_of_one_resort_serve_the_flight_set_prices_the_room_from_the_lower_id()
    {
        await using var database = await SeededAsync
        (
            seed =>
            {
                seed.RoomResults.Add(new RoomResult { Id = Id(120), SearchRequestId = HigherRequest, RoomCategoryId = Id(110), TotalAmount = 4500.00m });
                seed.RoomResults.Add(new RoomResult { Id = Id(121), SearchRequestId = LowerRequest, RoomCategoryId = Id(110), TotalAmount = 4000.00m });
            }
        );

        await StoreAsync(database, 4912.40m);

        await using var context = database.NewContext();
        Assert.Equal(912.40m, (await context.FlightOptions.SingleAsync()).FareAmount);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_lookup_has_two_rooms_of_the_category_takes_the_cheaper()
    {
        await using var database = await SeededAsync
        (
            seed =>
            {
                seed.RoomResults.Add(new RoomResult { Id = Id(120), SearchRequestId = LowerRequest, RoomCategoryId = Id(110), TotalAmount = 4500.00m });
                seed.RoomResults.Add(new RoomResult { Id = Id(121), SearchRequestId = LowerRequest, RoomCategoryId = Id(110), TotalAmount = 4000.00m });
            }
        );

        await StoreAsync(database, 4912.40m);

        await using var context = database.NewContext();
        Assert.Equal(912.40m, (await context.FlightOptions.SingleAsync()).FareAmount);
    }



    private static async Task StoreAsync(TestDatabase database, decimal total)
    {
        var leg = new ScrapedLeg("XX", "123", "YY", "Main Cabin", "Q", Depart, new TimeOnly(8, 0), "HHH", new TimeOnly(11, 0), "GGG", IsOvernight: false);
        var back = leg with { DepartureDate = Depart.AddDays(7), DepartureAirportCode = "GGG", ArrivalAirportCode = "HHH" };
        var flights = new FlightsToStore
        {
            RunId = RunId,
            FlightSetId = FlightSetId,
            Status = WorkStatus.Succeeded,
            Attempt = Attempt,
            ResultSha256 = Hash,
            CapturedUtc = Leased.AddMinutes(1),
            Options =
            [
                new ScrapedItinerary
                (
                    total,
                    "BV",
                    new ScrapedDirection([leg], IsOvernight: false),
                    new ScrapedDirection([back], IsOvernight: false)
                ),
            ],
        };

        await using var context = database.NewContext();
        await new RunStore(context).StoreFlightsAsync(flights, CancellationToken.None);
    }



    /// <summary>
    /// One search of one resort, looked up for two check-in days in the run, both lookups served by
    /// the flight set;
    /// <paramref name="rooms"/> adds the priced rooms.
    /// </summary>
    private static async Task<TestDatabase> SeededAsync(Action<BarefootDbContext> rooms)
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Airports.Add(Airport(Gateway, "GGG"));
        seed.Airports.Add(Airport(Home, "HHH"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Leased });
        seed.FlightSets.Add
        (
            new FlightSet
            {
                Id = FlightSetId,
                RunId = RunId,
                OriginAirportId = Home,
                GatewayAirportId = Gateway,
                DepartDate = Depart,
                ReturnDate = Depart.AddDays(7),
                Cabin = Cabin.Business,
                AdultCount = 2,
                Status = WorkStatus.Pending,
                Attempt = Attempt,
                LeasedBy = "worker-1",
                LeaseExpiresUtc = Leased.AddMinutes(5),
            }
        );
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Leased });
        seed.SearchMatrices.Add
        (
            new SearchMatrix
            {
                Id = Search,
                OwnerId = Owner,
                Name = "Winter week",
                NormalizedName = SearchMatrix.NormalizeName("Winter week"),
                Brand = Brand.Sandals,
                Status = SearchStatus.Active,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.Recurring,
                CreatedUtc = Leased,
            }
        );
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Bay,
                Code = "RES1",
                Name = "Example Bay Resort",
                Brand = Brand.Sandals,
                Island = "Example Island",
                GatewayAirportId = Gateway,
                FirstSeenUtc = Leased,
            }
        );
        seed.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = Part,
                RunId = RunId,
                SearchMatrixId = Search,
                FirstCheckIn = Depart,
                LastCheckIn = Depart,
                Stage = SearchRunStage.Exploded,
            }
        );
        seed.SearchRequests.Add(Request(HigherRequest, Depart.AddDays(1)));
        seed.SearchRequests.Add(Request(LowerRequest, Depart));
        seed.SearchItems.Add(new SearchItem { Id = Id(91), MatrixRunId = Part, SearchRequestId = HigherRequest, Cabin = Cabin.Business });
        seed.SearchItems.Add(new SearchItem { Id = Id(90), MatrixRunId = Part, SearchRequestId = LowerRequest, Cabin = Cabin.Business });
        seed.SearchItemFlightSets.Add(new SearchItemFlightSet { Id = Id(101), SearchItemId = Id(91), FlightSetId = FlightSetId });
        seed.SearchItemFlightSets.Add(new SearchItemFlightSet { Id = Id(100), SearchItemId = Id(90), FlightSetId = FlightSetId });
        seed.RoomCategories.Add(new RoomCategory { Id = Id(110), ResortId = Bay, Code = "BV", Name = "Example Room", FirstSeenUtc = Leased, LastSeenUtc = Leased });
        rooms(seed);
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchRequest Request(Guid id, DateOnly checkIn)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = RunId,
            ResortId = Bay,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(7),
            AdultCount = 2,
            RunOrder = 50,
            Status = WorkStatus.Succeeded,
        };
    }



    private static Airport Airport(Guid id, string code)
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = "Example International",
            City = "Example City",
            Country = "Exampleland",
            FirstSeenUtc = Leased,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
