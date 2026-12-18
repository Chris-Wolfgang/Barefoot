using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Catalog;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// A room-vocabulary value that later runs no longer show is never deleted: it stays, with the
/// instant it was last seen, so it can be told stale and greyed (DESIGN §7; Barefoot#93). On SQLite.
/// </summary>
public sealed class StaleVocabularyTests
{
    private static readonly Guid Bay = Id(20);

    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);



    [Fact]
    public async Task StoreRoomsAsync_when_later_runs_no_longer_show_a_value_keeps_it_with_the_instant_it_was_last_seen()
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, 1, ["Private pool", "Butler"]);
        await StoreAsync(database, 2, ["Private pool"]);
        await StoreAsync(database, 3, ["Private pool"]);

        await using var context = database.NewContext();
        var store = new VocabularyStore(context);
        var features = await store.ReadValuesAsync(VocabularyKind.RoomFeature, CancellationToken.None);
        Assert.Equal(["Butler", "Private pool"], features.Select(value => value.Value));
        var unseen = features[0];
        Assert.Equal(CapturedIn(1), unseen.LastSeenUtc);
        Assert.Equal(CapturedIn(3), features[1].LastSeenUtc);
        var runStarts = await store.ReadRunStartsAsync(CancellationToken.None);
        Assert.Equal(2, runStarts.Count(started => started > unseen.LastSeenUtc));
        var stored = await context.VocabularyValues.SingleAsync(value => value.Id == unseen.Id);
        Assert.Equal(CapturedIn(1), stored.FirstSeenUtc);
        Assert.Equal(1, await context.RoomResultFeatures.CountAsync(feature => feature.VocabularyValueId == unseen.Id));
    }



    [Fact]
    public async Task Model_when_built_gives_a_vocabulary_value_no_foreign_key_and_restricts_every_one_that_names_it()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var vocabulary = context.Model.FindEntityType(typeof(VocabularyValue))!;

        Assert.Empty(vocabulary.GetForeignKeys());
        var naming = vocabulary
            .GetReferencingForeignKeys()
            .ToList();
        Assert.Equal
        (
            [
                $"{nameof(RoomResult)}.{nameof(RoomResult.RoomLevelId)}",
                $"{nameof(RoomResult)}.{nameof(RoomResult.RoomTypeId)}",
                $"{nameof(RoomResult)}.{nameof(RoomResult.RoomViewId)}",
                $"{nameof(RoomResultFeature)}.{nameof(RoomResultFeature.VocabularyValueId)}",
                $"{nameof(SearchRoomFilter)}.{nameof(SearchRoomFilter.VocabularyValueId)}",
            ],
            naming
                .Select(foreignKey => $"{foreignKey.DeclaringEntityType.ClrType.Name}.{foreignKey.Properties.Single().Name}")
                .Order(StringComparer.Ordinal)
        );
        Assert.All(naming, foreignKey => Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior));
    }



    private static async Task StoreAsync(TestDatabase database, int run, string[] features)
    {
        await using var context = database.NewContext();
        var card = new ScrapedRoom
        (
            "BV",
            "Beachfront Villa",
            "Butler",
            4100.50m,
            IsSoldOut: false,
            RemainingRoomCount: 2,
            "Ocean",
            "Villa",
            features
        );

        var isStored = await new RunStore(context).StoreRoomsAsync
        (
            new RoomsToStore
            {
                RunId = Id(40 + run),
                RequestId = Id(50 + run),
                Status = WorkStatus.Succeeded,
                Attempt = Id(60 + run),
                ResultSha256 = new string('a', 64),
                CapturedUtc = CapturedIn(run),
                Rooms = [card],
            },
            CancellationToken.None
        );

        Assert.True(isStored);
    }



    private static DateTimeOffset StartOf(int run)
    {
        return Monday.AddDays(run);
    }



    private static DateTimeOffset CapturedIn(int run)
    {
        return StartOf(run).AddMinutes(1);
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
                FirstSeenUtc = Monday,
            }
        );
        foreach (var run in new[] { 1, 2, 3 })
        {
            seed.Runs.Add(new Run { Id = Id(40 + run), Trigger = "schedule", Status = run == 3 ? RunStatus.InProgress : RunStatus.Complete, StartedUtc = StartOf(run) });
            seed.SearchRequests.Add
            (
                new SearchRequest
                {
                    Id = Id(50 + run),
                    RunId = Id(40 + run),
                    ResortId = Bay,
                    CheckIn = new DateOnly(2027, 1, 9),
                    CheckOut = new DateOnly(2027, 1, 16),
                    AdultCount = 2,
                    RunOrder = 50,
                    Status = WorkStatus.Pending,
                    Attempt = Id(60 + run),
                    AttemptCount = 1,
                    LeasedBy = "worker-1",
                    LeaseExpiresUtc = StartOf(run).AddMinutes(5),
                }
            );
        }

        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
