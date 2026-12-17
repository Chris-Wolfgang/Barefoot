using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// A result whose save lost to another leaves nothing tracked behind it, so a later save on the
/// same context does not try those rows again. On SQLite.
/// </summary>
public sealed class RunStoreOvertakenForgetsTests
{
    private static readonly Guid Bay = Id(20);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid RequestId = Id(50);

    private static readonly Guid Attempt = Id(60);

    private static readonly DateTimeOffset Leased = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task StoreRoomsAsync_when_the_same_result_is_stored_between_its_read_and_its_write_leaves_nothing_tracked()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(StoreMeanwhileAsync);

        var isStored = await new RunStore(overtaken).StoreRoomsAsync(Result(), CancellationToken.None);

        Assert.False(isStored);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    private static async Task StoreMeanwhileAsync(TestDatabase database)
    {
        await using var context = database.NewContext();

        await new RunStore(context).StoreRoomsAsync(Result(), CancellationToken.None);
    }



    private static RoomsToStore Result()
    {
        return new RoomsToStore
        {
            RunId = RunId,
            RequestId = RequestId,
            Status = WorkStatus.Succeeded,
            Attempt = Attempt,
            ResultSha256 = new string('a', 64),
            CapturedUtc = Leased.AddMinutes(1),
            Rooms =
            [
                new ScrapedRoom
                (
                    "BV",
                    "Beachfront Villa",
                    "Butler",
                    4100.50m,
                    IsSoldOut: false,
                    RemainingRoomCount: 2,
                    "Ocean",
                    "Villa",
                    ["Private pool"]
                ),
            ],
        };
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Bay,
                Code = "RES1",
                Name = "Example Bay Resort",
                Brand = Brand.Sandals,
                Island = "Example Island",
                FirstSeenUtc = Leased,
            }
        );
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Leased });
        seed.SearchRequests.Add
        (
            new SearchRequest
            {
                Id = RequestId,
                RunId = RunId,
                ResortId = Bay,
                CheckIn = CheckIn,
                CheckOut = CheckIn.AddDays(7),
                AdultCount = 2,
                RunOrder = 50,
                Status = WorkStatus.Pending,
                Attempt = Attempt,
                AttemptCount = 1,
                LeasedBy = "worker-1",
                LeaseExpiresUtc = Leased.AddMinutes(5),
            }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
