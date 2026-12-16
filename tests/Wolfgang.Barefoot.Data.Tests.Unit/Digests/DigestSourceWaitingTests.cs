using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// A search's digest counts every lookup it still waits on, rooms and flights together, and a
/// search without flights names no cabin even when one is stored (ADR 0006). On SQLite.
/// </summary>
public sealed class DigestSourceWaitingTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid SearchId = Id(10);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid Part = Id(50);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadProgressAsync_when_a_room_and_a_flight_lookup_wait_counts_both()
    {
        await using var database = await SeededAsync(includeFlights: true);
        await using var context = database.NewContext();

        var progress = await new DigestSource(context).ReadProgressAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal(2, progress.WaitingCount);
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_has_no_flights_names_no_cabin_even_if_one_is_stored()
    {
        await using var database = await SeededAsync(includeFlights: false);
        await using var context = database.NewContext();

        var search = await new DigestSource(context).ReadSearchAsync(RunId, SearchId, CancellationToken.None);

        Assert.NotNull(search);
        Assert.Null(search.Cabin);
    }



    /// <summary>
    /// One search in the run, with one room lookup and one flight lookup that both wait. Its row
    /// names a cabin whether or not it wants flights.
    /// </summary>
    private static async Task<TestDatabase> SeededAsync(bool includeFlights)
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
                IncludeFlights = includeFlights,
                Cabin = Cabin.Business,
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
                LastCheckIn = CheckIn,
                Stage = SearchRunStage.Exploded,
            }
        );
        seed.SearchRequests.Add
        (
            new SearchRequest
            {
                Id = Id(60),
                RunId = RunId,
                ResortId = Bay,
                CheckIn = CheckIn,
                CheckOut = CheckIn.AddDays(7),
                AdultCount = 2,
                RunOrder = SearchDefinition.NormalRunOrder,
                Status = WorkStatus.Pending,
            }
        );
        seed.SearchItems.Add(new SearchItem { Id = Id(70), MatrixRunId = Part, SearchRequestId = Id(60) });
        seed.FlightSets.Add
        (
            new FlightSet
            {
                Id = Id(80),
                RunId = RunId,
                OriginAirportId = Home,
                GatewayAirportId = Gateway,
                DepartDate = CheckIn,
                ReturnDate = CheckIn.AddDays(7),
                Cabin = Cabin.Business,
                AdultCount = 2,
                Status = WorkStatus.Pending,
            }
        );
        seed.SearchItemFlightSets.Add(new SearchItemFlightSet { Id = Id(100), SearchItemId = Id(70), FlightSetId = Id(80) });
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
            FirstSeenUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
