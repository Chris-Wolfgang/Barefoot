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
/// A round trip whose total is less than the room alone is stored with an airfare below zero, and
/// each Admin gets an Open issue about the run (Barefoot#897). On SQLite.
/// </summary>
public sealed class RunStoreNegativeFareTests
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



    [Fact]
    public async Task StoreFlightsAsync_when_totals_are_less_than_the_room_stores_the_airfares_below_zero_and_tells_each_Admin_once()
    {
        await using var database = await SeededAsync();

        var isStored = await StoreAsync(database, RoomAmount - 12.50m, RoomAmount - 50.00m, RoomAmount + 900.00m);

        await using var context = database.NewContext();
        Assert.True(isStored);
        Assert.Equal
        (
            [-50.00m, -12.50m, 900.00m],
            (await context.FlightOptions.Select(option => option.FareAmount).ToListAsync()).Order()
        );
        var issues = await context.OpenIssues.OrderBy(issue => issue.UserId).ToListAsync();
        Assert.Equal([Admin, OtherAdmin], issues.Select(issue => issue.UserId));
        Assert.All
        (
            issues,
            issue =>
            {
                Assert.Equal(IssueKind.NegativeFareStored, issue.Kind);
                Assert.Equal(RunId, issue.TargetId);
                Assert.Equal(Captured, issue.RaisedUtc);
                Assert.Equal
                (
                    "A run stored 2 airfare(s) below zero: the total with flights, 3950.00, was less than the BV room alone, 4000.00.",
                    issue.Subject
                );
                Assert.Null(issue.ResolvedUtc);
            }
        );
    }



    [Theory]
    [InlineData(0.00)]
    [InlineData(0.01)]
    [InlineData(912.40)]
    public async Task StoreFlightsAsync_when_no_airfare_is_below_zero_raises_no_issue(double fare)
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, RoomAmount + (decimal)fare);

        await using var context = database.NewContext();
        Assert.Equal((decimal)fare, (await context.FlightOptions.SingleAsync()).FareAmount);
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

        var isStored = await StoreAsync(database, RoomAmount - 50.00m);

        await using var context = database.NewContext();
        Assert.False(isStored);
        Assert.Empty(await context.OpenIssues.ToListAsync());
    }



    [Fact]
    public async Task StoreFlightsAsync_when_an_Admin_has_the_runs_issue_open_raises_it_only_for_the_other()
    {
        await using var database = await SeededAsync();
        await using (var seed = database.NewContext())
        {
            seed.OpenIssues.Add
            (
                new OpenIssue
                {
                    Id = Id(130),
                    UserId = Admin,
                    Kind = IssueKind.NegativeFareStored,
                    Subject = "Raised before.",
                    ResolvesWhen = "Nothing.",
                    TargetId = RunId,
                    RaisedUtc = Leased,
                }
            );
            await seed.SaveChangesAsync();
        }

        await StoreAsync(database, RoomAmount - 50.00m);

        await using var context = database.NewContext();
        var issues = await context.OpenIssues.OrderBy(issue => issue.UserId).ToListAsync();
        Assert.Equal([Admin, OtherAdmin], issues.Select(issue => issue.UserId));
        Assert.Equal("Raised before.", issues[0].Subject);
    }



    private static async Task<bool> StoreAsync(TestDatabase database, params decimal[] totals)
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
            CapturedUtc = Captured,
            Options = totals
                .Select
                (
                    total => new ScrapedItinerary
                    (
                        total,
                        "BV",
                        new ScrapedDirection([leg], IsOvernight: false),
                        new ScrapedDirection([back], IsOvernight: false)
                    )
                )
                .ToList(),
        };

        await using var context = database.NewContext();

        return await new RunStore(context).StoreFlightsAsync(flights, CancellationToken.None);
    }



    /// <summary>
    /// One search of one resort, looked up for one check-in day and served by the flight set, its
    /// "BV" room priced at <see cref="RoomAmount"/>; two Admins and an Editor.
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
                Status = WorkStatus.Succeeded,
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
