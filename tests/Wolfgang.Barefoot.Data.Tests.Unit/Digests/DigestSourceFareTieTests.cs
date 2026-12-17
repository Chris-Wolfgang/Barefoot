using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// When two stays of a search share a flight set, each of its round trips is given once per stay,
/// from the same airport at the same fare; those come in the order of the stays' ids (ADR 0006).
/// On SQLite.
/// </summary>
public sealed class DigestSourceFareTieTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid SearchId = Id(10);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid Part = Id(50);

    private static readonly Guid FlightSetId = Id(80);

    private static readonly Guid LowerStay = Id(70);

    private static readonly Guid HigherStay = Id(71);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadFaresAsync_when_two_stays_share_a_round_trip_gives_the_lower_stay_id_first()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal
        (
            [LowerStay, HigherStay],
            fares.Select(fare => fare.SearchItemId)
        );
    }



    /// <summary>
    /// One search with two stays at one resort, a day apart, both flown by the same flight set with
    /// one round trip; the higher stay id is stored first.
    /// </summary>
    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add
        (
            new SearchMatrix
            {
                Id = SearchId,
                OwnerId = Owner,
                Name = "Winter week",
                NormalizedName = SearchMatrix.NormalizeName("Winter week"),
                Brand = Brand.Sandals,
                Status = SearchStatus.Active,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.Recurring,
                IncludeFlights = true,
                Cabin = Cabin.Economy,
                CreatedUtc = Now,
            }
        );
        seed.Airports.AddRange(Airport(Gateway, "GGG"), Airport(Home, "AAA"));
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Bay,
                Code = "RES1",
                Name = "Example Bay",
                Brand = Brand.Sandals,
                Island = "Example Island",
                GatewayAirportId = Gateway,
                FirstSeenUtc = Now,
            }
        );
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = Part,
                RunId = RunId,
                SearchMatrixId = SearchId,
                FirstCheckIn = CheckIn,
                LastCheckIn = CheckIn.AddDays(1),
                Stage = SearchRunStage.Downloaded,
            }
        );
        seed.SearchRequests.AddRange(Request(Id(61), CheckIn.AddDays(1)), Request(Id(60), CheckIn));
        seed.SearchItems.AddRange
        (
            new SearchItem { Id = HigherStay, MatrixRunId = Part, SearchRequestId = Id(61) },
            new SearchItem { Id = LowerStay, MatrixRunId = Part, SearchRequestId = Id(60) }
        );
        seed.FlightSets.Add
        (
            new FlightSet
            {
                Id = FlightSetId,
                RunId = RunId,
                OriginAirportId = Home,
                GatewayAirportId = Gateway,
                DepartDate = CheckIn,
                ReturnDate = CheckIn.AddDays(7),
                Cabin = Cabin.Economy,
                AdultCount = 2,
                Status = WorkStatus.Succeeded,
            }
        );
        seed.SearchItemFlightSets.AddRange
        (
            new SearchItemFlightSet { Id = Id(101), SearchItemId = HigherStay, FlightSetId = FlightSetId },
            new SearchItemFlightSet { Id = Id(100), SearchItemId = LowerStay, FlightSetId = FlightSetId }
        );
        seed.FlightOptions.Add(new FlightOption { Id = Id(90), FlightSetId = FlightSetId, FareAmount = 1100m });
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
            RunOrder = SearchDefinition.NormalRunOrder,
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
            FirstSeenUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
