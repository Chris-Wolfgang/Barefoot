using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// Rooms of the same name on the same check-in day at two resorts are given in the order of the
/// resorts' ids, so a digest lists them the same way every run (ADR 0006). On SQLite.
/// </summary>
public sealed class DigestSourceRoomTieTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid SearchId = Id(10);

    private static readonly Guid LowerResort = Id(20);

    private static readonly Guid HigherResort = Id(21);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid Part = Id(50);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadRoomsAsync_when_two_resorts_have_a_room_of_the_same_name_on_the_same_day_gives_the_lower_resort_id_first()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(RunId, SearchId, CancellationToken.None);

        Assert.Equal
        (
            [LowerResort, HigherResort],
            rooms.Select(room => room.ResortId)
        );
    }



    /// <summary>One search of two resorts, each with a "Garden Villa" on the same day; stored higher id first.</summary>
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
                CreatedUtc = Now,
            }
        );
        seed.Resorts.AddRange(Resort(HigherResort, "AAA"), Resort(LowerResort, "BBB"));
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
                Stage = SearchRunStage.Downloaded,
            }
        );
        seed.SearchRequests.AddRange(Request(Id(61), HigherResort), Request(Id(60), LowerResort));
        seed.SearchItems.AddRange
        (
            new SearchItem { Id = Id(71), MatrixRunId = Part, SearchRequestId = Id(61) },
            new SearchItem { Id = Id(70), MatrixRunId = Part, SearchRequestId = Id(60) }
        );
        seed.RoomCategories.AddRange(Category(Id(81), HigherResort), Category(Id(80), LowerResort));
        seed.RoomResults.AddRange
        (
            new RoomResult { Id = Id(91), SearchRequestId = Id(61), RoomCategoryId = Id(81), TotalAmount = 3000m },
            new RoomResult { Id = Id(90), SearchRequestId = Id(60), RoomCategoryId = Id(80), TotalAmount = 3000m }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Resort Resort(Guid id, string code)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = "Example " + code,
            Brand = Brand.Sandals,
            Island = "Example Island",
            FirstSeenUtc = Now,
        };
    }



    private static SearchRequest Request(Guid id, Guid resortId)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = RunId,
            ResortId = resortId,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            AdultCount = 2,
            RunOrder = SearchDefinition.NormalRunOrder,
            Status = WorkStatus.Succeeded,
        };
    }



    private static RoomCategory Category(Guid id, Guid resortId)
    {
        return new RoomCategory
        {
            Id = id,
            ResortId = resortId,
            Code = "GV",
            Name = "Garden Villa",
            FirstSeenUtc = Now,
            LastSeenUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
