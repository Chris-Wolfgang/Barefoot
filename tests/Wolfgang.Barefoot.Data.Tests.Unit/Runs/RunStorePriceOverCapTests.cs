using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// A room or flight lookup whose scraper skipped cards priced above $99,999.99 is stored as usual,
/// and each Admin gets an Open issue about the run (Barefoot#916). On SQLite.
/// </summary>
public sealed class RunStorePriceOverCapTests
{
    private const decimal RoomAmount = 4000.00m;

    private static readonly string Hash = new('3', 64);

    private static readonly Guid Owner = Id(1);

    private static readonly Guid Admin = Id(2);

    private static readonly Guid OtherAdmin = Id(3);

    private static readonly Guid Search = Id(10);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid FlightSetId = Id(50);

    private static readonly Guid Attempt = Id(60);

    private static readonly Guid Part = Id(70);

    private static readonly Guid Request = Id(80);

    private static readonly DateTimeOffset Leased = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Captured = Leased.AddMinutes(1);

    private static readonly DateOnly Depart = new(2027, 1, 9);

    private static readonly SkippedPrice Skipped = new(2, "OWB", "$128,418.50");



    [Fact]
    public async Task StoreRoomsAsync_when_cards_were_skipped_stores_the_result_and_tells_each_Admin_once()
    {
        await using var database = await SeededAsync();

        var isStored = await StoreRoomsAsync(database, [Skipped, Skipped with { CardNumber = 3 }]);

        await using var context = database.NewContext();
        Assert.True(isStored);
        Assert.Equal(WorkStatus.Succeeded, (await context.SearchRequests.SingleAsync()).Status);
        var issues = await context.OpenIssues.OrderBy(issue => issue.UserId).ToListAsync();
        Assert.Equal([Admin, OtherAdmin], issues.Select(issue => issue.UserId));
        Assert.All
        (
            issues,
            issue =>
            {
                Assert.Equal(IssueKind.PriceOverCap, issue.Kind);
                Assert.Equal(RunId, issue.TargetId);
                Assert.Equal(Captured, issue.RaisedUtc);
                Assert.Equal("A room lookup skipped 2 card(s) priced above $99,999.99: card 2, room OWB, $128,418.50.", issue.Subject);
                Assert.Null(issue.ResolvedUtc);
            }
        );
    }



    [Fact]
    public async Task StoreRoomsAsync_when_no_card_was_skipped_raises_no_issue()
    {
        await using var database = await SeededAsync();

        Assert.True(await StoreRoomsAsync(database, []));

        await using var context = database.NewContext();
        Assert.Empty(await context.OpenIssues.ToListAsync());
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_result_is_not_stored_raises_no_issue()
    {
        await using var database = await SeededAsync();
        await using (var settle = database.NewContext())
        {
            var request = await settle.SearchRequests.SingleAsync();
            request.ResultSha256 = Hash;
            await settle.SaveChangesAsync();
        }

        var isStored = await StoreRoomsAsync(database, [Skipped]);

        await using var context = database.NewContext();
        Assert.False(isStored);
        Assert.Empty(await context.OpenIssues.ToListAsync());
    }



    [Fact]
    public async Task StoreFlightsAsync_when_cards_were_skipped_stores_the_result_and_tells_each_Admin_once()
    {
        await using var database = await SeededAsync();

        var isStored = await StoreFlightsAsync(database, [Skipped with { RoomCategoryCode = "BV" }]);

        await using var context = database.NewContext();
        Assert.True(isStored);
        Assert.Equal(WorkStatus.Succeeded, (await context.FlightSets.SingleAsync()).Status);
        var issues = await context.OpenIssues.ToListAsync();
        Assert.Equal(2, issues.Count);
        Assert.All
        (
            issues,
            issue =>
            {
                Assert.Equal(IssueKind.PriceOverCap, issue.Kind);
                Assert.Equal(RunId, issue.TargetId);
                Assert.Equal("A flight lookup skipped 1 card(s) priced above $99,999.99: card 2, room BV, $128,418.50.", issue.Subject);
            }
        );
    }



    [Fact]
    public async Task StoreFlightsAsync_when_no_card_was_skipped_raises_no_issue()
    {
        await using var database = await SeededAsync();

        Assert.True(await StoreFlightsAsync(database, []));

        await using var context = database.NewContext();
        Assert.Empty(await context.OpenIssues.ToListAsync());
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_result_is_not_stored_raises_no_issue()
    {
        await using var database = await SeededAsync();
        await using (var settle = database.NewContext())
        {
            var flightSet = await settle.FlightSets.SingleAsync();
            flightSet.ResultSha256 = Hash;
            await settle.SaveChangesAsync();
        }

        var isStored = await StoreFlightsAsync(database, [Skipped]);

        await using var context = database.NewContext();
        Assert.False(isStored);
        Assert.Empty(await context.OpenIssues.ToListAsync());
    }



    private static async Task<bool> StoreRoomsAsync(TestDatabase database, IReadOnlyList<SkippedPrice> skipped)
    {
        var rooms = new RoomsToStore
        {
            RunId = RunId,
            RequestId = Request,
            Status = WorkStatus.Succeeded,
            Attempt = Attempt,
            ResultSha256 = Hash,
            CapturedUtc = Captured,
            SkippedPrices = skipped,
        };

        await using var context = database.NewContext();

        return await new RunStore(context).StoreRoomsAsync(rooms, CancellationToken.None);
    }



    private static async Task<bool> StoreFlightsAsync(TestDatabase database, IReadOnlyList<SkippedPrice> skipped)
    {
        var flights = new FlightsToStore
        {
            RunId = RunId,
            FlightSetId = FlightSetId,
            Status = WorkStatus.Succeeded,
            Attempt = Attempt,
            ResultSha256 = Hash,
            CapturedUtc = Captured,
            SkippedPrices = skipped,
        };

        await using var context = database.NewContext();

        return await new RunStore(context).StoreFlightsAsync(flights, CancellationToken.None);
    }



    /// <summary>
    /// One search of one resort, looked up for one check-in day and served by the flight set, both
    /// claimed; its "BV" room priced at <see cref="RoomAmount"/>; two Admins and an Editor.
    /// </summary>
    private static async Task<TestDatabase> SeededAsync()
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
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", Role = UserRole.Editor, LastSeenUtc = Leased },
            new AppUser { Oid = Admin, DisplayName = "Alex", Email = "alex@example.com", Role = UserRole.Admin, LastSeenUtc = Leased },
            new AppUser { Oid = OtherAdmin, DisplayName = "Robin", Email = "robin@example.com", Role = UserRole.Admin, LastSeenUtc = Leased }
        );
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
        seed.SearchRequests.Add
        (
            new SearchRequest
            {
                Id = Request,
                RunId = RunId,
                ResortId = Bay,
                CheckIn = Depart,
                CheckOut = Depart.AddDays(7),
                AdultCount = 2,
                RunOrder = 50,
                Status = WorkStatus.Pending,
                Attempt = Attempt,
                LeasedBy = "worker-1",
                LeaseExpiresUtc = Leased.AddMinutes(5),
            }
        );
        seed.SearchItems.Add(new SearchItem { Id = Id(90), MatrixRunId = Part, SearchRequestId = Request, Cabin = Cabin.Business });
        seed.SearchItemFlightSets.Add(new SearchItemFlightSet { Id = Id(100), SearchItemId = Id(90), FlightSetId = FlightSetId });
        seed.RoomCategories.Add(new RoomCategory { Id = Id(110), ResortId = Bay, Code = "BV", Name = "Example Room", FirstSeenUtc = Leased, LastSeenUtc = Leased });
        seed.RoomResults.Add(new RoomResult { Id = Id(120), SearchRequestId = Request, RoomCategoryId = Id(110), TotalAmount = RoomAmount });
        await seed.SaveChangesAsync();

        return database;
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
