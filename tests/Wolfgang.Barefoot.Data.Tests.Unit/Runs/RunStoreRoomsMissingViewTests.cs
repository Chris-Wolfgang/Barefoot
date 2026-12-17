using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// A room card that names no view is stored with none, whatever views the other cards of the
/// lookup name (DESIGN §7 and §8). On SQLite.
/// </summary>
public sealed class RunStoreRoomsMissingViewTests
{
    private const string Hash = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";

    // Any text a card can name as its view; this one is also the text Stryker puts in place of
    // the empty text a missing view is looked up by, so the test tells the two apart.
    private const string NamedView = "Stryker was here!";

    private static readonly Guid Bay = Id(20);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid RequestId = Id(50);

    private static readonly Guid Attempt = Id(60);

    private static readonly DateTimeOffset Leased = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task StoreRoomsAsync_when_a_card_names_no_view_gives_it_none_even_if_another_card_names_one()
    {
        await using var database = await SeededAsync();
        var named = Card("BV", NamedView);
        var unnamed = Card("OV", view: null);

        await using (var context = database.NewContext())
        {
            await new RunStore(context).StoreRoomsAsync(Result(named, unnamed), CancellationToken.None);
        }

        await using var read = database.NewContext();
        var view = await read.VocabularyValues.SingleAsync(value => value.Kind == VocabularyKind.RoomView);
        var results = await read
            .RoomResults
            .Join(read.RoomCategories, result => result.RoomCategoryId, category => category.Id, (result, category) => new { category.Code, result.RoomViewId })
            .ToListAsync();

        Assert.Equal(NamedView, view.Value);
        Assert.Equal(view.Id, results.Single(result => string.Equals(result.Code, "BV", StringComparison.Ordinal)).RoomViewId);
        Assert.Null(results.Single(result => string.Equals(result.Code, "OV", StringComparison.Ordinal)).RoomViewId);
    }



    private static RoomsToStore Result(params ScrapedRoom[] cards)
    {
        return new RoomsToStore
        {
            RunId = RunId,
            RequestId = RequestId,
            Status = WorkStatus.Succeeded,
            Attempt = Attempt,
            ResultSha256 = Hash,
            CapturedUtc = Leased.AddMinutes(1),
            Rooms = cards,
        };
    }



    private static ScrapedRoom Card(string code, string? view)
    {
        return new ScrapedRoom
        (
            code,
            "Room " + code,
            "Butler",
            4100.50m,
            IsSoldOut: false,
            RemainingRoomCount: 2,
            view,
            Type: null,
            []
        );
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
