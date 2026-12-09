using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Configurations;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store keeps the result of a room lookup: the rooms, their categories, the vocabulary
/// values they name, and where the lookup stands (ADR 0003; DESIGN §7 and §8). On SQLite.
/// </summary>
public sealed class RunStoreRoomsTests
{
    private const string Hash = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid RequestId = Id(50);

    private static readonly Guid Attempt = Id(60);

    private static readonly DateTimeOffset Leased = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Captured = Leased.AddMinutes(1);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadLookupAttemptAsync_when_the_run_has_the_lookup_gives_what_its_row_says()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var attempt = await new RunStore(context).ReadLookupAttemptAsync(RunId, RequestId, CancellationToken.None);

        Assert.NotNull(attempt);
        Assert.Equal(Attempt, attempt.Attempt);
        Assert.Equal(Leased.AddMinutes(5), attempt.LeaseExpiresUtc);
        Assert.Null(attempt.ResultSha256);
    }



    [Fact]
    public async Task ReadLookupAttemptAsync_when_the_lookup_is_unknown_or_of_another_run_returns_null()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        Assert.Null(await store.ReadLookupAttemptAsync(RunId, Id(99), CancellationToken.None));
        Assert.Null(await store.ReadLookupAttemptAsync(OtherRunId, RequestId, CancellationToken.None));
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_result_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("rooms", () => store.StoreRoomsAsync(null!, CancellationToken.None));
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoreRoomsAsync_when_the_run_has_no_such_lookup_throws_and_stores_nothing(bool otherRun)
    {
        await using var database = await SeededAsync();
        var rooms = otherRun
            ? Result(Card()) with { RunId = OtherRunId }
            : Result(Card()) with { RequestId = Id(99) };

        await Assert.ThrowsAsync<InvalidOperationException>(() => StoreAsync(database, rooms));

        await using var context = database.NewContext();
        Assert.Empty(await context.RoomResults.ToListAsync());
        Assert.Empty(await context.VocabularyValues.ToListAsync());
        Assert.Null((await context.SearchRequests.SingleAsync()).ResultSha256);
    }



    [Fact]
    public async Task StoreRoomsAsync_when_rooms_were_found_settles_the_lookup_and_gives_its_lease_back()
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result(Card()));

        await using var context = database.NewContext();
        var request = await context.SearchRequests.SingleAsync();
        Assert.Equal(WorkStatus.Succeeded, request.Status);
        Assert.Equal(Hash, request.ResultSha256);
        Assert.Equal(Captured, request.CapturedUtc);
        Assert.Null(request.LastError);
        Assert.Null(request.LeasedBy);
        Assert.Null(request.LeaseExpiresUtc);
        Assert.Equal(Attempt, request.Attempt);
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_lookup_says_another_attempt_stores_nothing_and_says_so()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var isStored = await new RunStore(context).StoreRoomsAsync(Result(Card()) with { Attempt = Id(61) }, CancellationToken.None);

        Assert.False(isStored);
        Assert.Empty(await context.RoomResults.ToListAsync());
        Assert.Null((await context.SearchRequests.SingleAsync()).ResultSha256);
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_lookup_has_a_result_already_stores_nothing_more_and_says_so()
    {
        await using var database = await SeededAsync();
        await StoreAsync(database, Result(Card()));
        await using var context = database.NewContext();

        var isStored = await new RunStore(context).StoreRoomsAsync(Result(Card()), CancellationToken.None);

        Assert.False(isStored);
        Assert.Single(await context.RoomResults.ToListAsync());
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_same_result_is_stored_between_its_read_and_its_write_stores_the_rooms_once()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(meanwhile => StoreAsync(meanwhile, Result(Card())));

        var isStored = await new RunStore(overtaken).StoreRoomsAsync(Result(Card()), CancellationToken.None);

        await using var context = database.NewContext();
        Assert.False(isStored);
        Assert.Single(await context.RoomResults.ToListAsync());
        Assert.Single(await context.RoomCategories.ToListAsync());
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_save_fails_and_the_lookup_did_not_change_throws()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                other.RoomCategories.Add(new RoomCategory { Id = Id(98), ResortId = Bay, Code = "BV", Name = "Added meanwhile", FirstSeenUtc = Captured, LastSeenUtc = Captured });
                await other.SaveChangesAsync();
            }
        );

        await Assert.ThrowsAsync<DbUpdateException>(() => new RunStore(overtaken).StoreRoomsAsync(Result(Card()), CancellationToken.None));

        await using var context = database.NewContext();
        Assert.Empty(await context.RoomResults.ToListAsync());
        Assert.Null((await context.SearchRequests.SingleAsync()).ResultSha256);
    }



    [Fact]
    public async Task StoreRoomsAsync_when_a_card_is_new_stores_its_result_category_and_vocabulary()
    {
        await using var database = await SeededAsync();
        var card = Card() with { Features = [" Private pool ", "Butler", "Private pool", " "] };

        await StoreAsync(database, Result(card));

        await using var context = database.NewContext();
        var category = await context.RoomCategories.SingleAsync();
        Assert.Equal(Bay, category.ResortId);
        Assert.Equal("BV", category.Code);
        Assert.Equal("Beachfront Villa", category.Name);
        Assert.Equal(Captured, category.FirstSeenUtc);
        Assert.Equal(Captured, category.LastSeenUtc);
        var vocabulary = await context.VocabularyValues.ToListAsync();
        Assert.Equal
        (
            [
                (VocabularyKind.RoomLevel, "Butler"),
                (VocabularyKind.RoomView, "Ocean"),
                (VocabularyKind.RoomType, "Villa"),
                (VocabularyKind.RoomFeature, "Butler"),
                (VocabularyKind.RoomFeature, "Private pool"),
            ],
            vocabulary
                .OrderBy(value => value.Kind)
                .ThenBy(value => value.Value, StringComparer.Ordinal)
                .Select(value => (value.Kind, value.Value))
        );
        Assert.All(vocabulary, value => Assert.Equal(Captured, value.FirstSeenUtc));
        Assert.All(vocabulary, value => Assert.Equal(Captured, value.LastSeenUtc));
        var result = await context.RoomResults.SingleAsync();
        Assert.Equal(RequestId, result.SearchRequestId);
        Assert.Equal(category.Id, result.RoomCategoryId);
        Assert.Equal(IdOf(vocabulary, VocabularyKind.RoomLevel, "Butler"), result.RoomLevelId);
        Assert.Equal(IdOf(vocabulary, VocabularyKind.RoomView, "Ocean"), result.RoomViewId);
        Assert.Equal(IdOf(vocabulary, VocabularyKind.RoomType, "Villa"), result.RoomTypeId);
        Assert.False(result.IsSoldOut);
        Assert.Equal(2, result.RemainingRoomCount);
        Assert.Equal(4100.50m, result.TotalAmount);
        Assert.Null(result.RegularAmount);
        Assert.Null(result.Promotion);
        var features = await context.RoomResultFeatures.ToListAsync();
        Assert.All(features, feature => Assert.Equal(result.Id, feature.RoomResultId));
        Assert.Equal
        (
            new[] { IdOf(vocabulary, VocabularyKind.RoomFeature, "Butler"), IdOf(vocabulary, VocabularyKind.RoomFeature, "Private pool") }.Order(),
            features.Select(feature => (Guid?)feature.VocabularyValueId).Order()
        );
    }



    [Fact]
    public async Task StoreRoomsAsync_when_a_card_names_no_view_no_type_and_no_feature_leaves_them_empty()
    {
        await using var database = await SeededAsync();
        var card = Card() with { View = null, Type = "  ", Features = [], IsSoldOut = true, RemainingRoomCount = null, TotalAmount = null };

        await StoreAsync(database, Result(card));

        await using var context = database.NewContext();
        var result = await context.RoomResults.SingleAsync();
        Assert.NotNull(result.RoomLevelId);
        Assert.Null(result.RoomViewId);
        Assert.Null(result.RoomTypeId);
        Assert.True(result.IsSoldOut);
        Assert.Null(result.RemainingRoomCount);
        Assert.Null(result.TotalAmount);
        Assert.Empty(await context.RoomResultFeatures.ToListAsync());
        Assert.Equal(VocabularyKind.RoomLevel, (await context.VocabularyValues.SingleAsync()).Kind);
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_category_and_the_values_are_known_marks_them_as_seen_again()
    {
        await using var database = await SeededAsync();
        var knownCategory = Id(70);
        var knownLevel = Id(71);
        await using (var seed = database.NewContext())
        {
            seed.RoomCategories.Add(Category(knownCategory, Bay, "BV", "Old name"));
            seed.RoomCategories.Add(Category(Id(72), Cove, "BV", "Other resort"));
            seed.VocabularyValues.Add(Value(knownLevel, VocabularyKind.RoomLevel, "Butler"));
            seed.VocabularyValues.Add(Value(Id(73), VocabularyKind.RoomView, "Butler"));
            seed.VocabularyValues.Add(Value(Id(74), VocabularyKind.RoomLevel, "butler"));
            await seed.SaveChangesAsync();
        }

        await StoreAsync(database, Result(Card() with { CategoryCode = " BV ", Name = " Beachfront Villa " }));

        await using var context = database.NewContext();
        var category = await context.RoomCategories.SingleAsync(row => row.Id == knownCategory);
        Assert.Equal("Beachfront Villa", category.Name);
        Assert.Equal(Leased.AddDays(-30), category.FirstSeenUtc);
        Assert.Equal(Captured, category.LastSeenUtc);
        var otherResort = await context.RoomCategories.SingleAsync(row => row.ResortId == Cove);
        Assert.Equal("Other resort", otherResort.Name);
        Assert.Equal(Leased.AddDays(-30), otherResort.LastSeenUtc);
        Assert.Equal(2, await context.RoomCategories.CountAsync());
        var level = await context.VocabularyValues.SingleAsync(row => row.Id == knownLevel);
        Assert.Equal(Leased.AddDays(-30), level.FirstSeenUtc);
        Assert.Equal(Captured, level.LastSeenUtc);
        Assert.Equal(Leased.AddDays(-30), (await context.VocabularyValues.SingleAsync(row => row.Id == Id(73))).LastSeenUtc);
        Assert.Equal(Leased.AddDays(-30), (await context.VocabularyValues.SingleAsync(row => row.Id == Id(74))).LastSeenUtc);
        var result = await context.RoomResults.SingleAsync();
        Assert.Equal(knownCategory, result.RoomCategoryId);
        Assert.Equal(knownLevel, result.RoomLevelId);
    }



    [Fact]
    public async Task StoreRoomsAsync_when_a_known_value_is_named_by_no_card_keeps_it_as_it_was()
    {
        await using var database = await SeededAsync();
        var unseen = Id(75);
        await using (var seed = database.NewContext())
        {
            seed.VocabularyValues.Add(Value(unseen, VocabularyKind.RoomFeature, "Rooftop terrace"));
            await seed.SaveChangesAsync();
        }

        await StoreAsync(database, Result(Card()));

        await using var context = database.NewContext();
        var kept = await context.VocabularyValues.SingleAsync(row => row.Id == unseen);
        Assert.Equal("Rooftop terrace", kept.Value);
        Assert.Equal(Leased.AddDays(-30), kept.FirstSeenUtc);
        Assert.Equal(Leased.AddDays(-30), kept.LastSeenUtc);
        Assert.Equal(5, await context.VocabularyValues.CountAsync());
    }



    [Fact]
    public async Task StoreRoomsAsync_when_several_cards_share_a_category_and_values_stores_each_once()
    {
        await using var database = await SeededAsync();
        var second = Card() with { Name = "Beachfront Villa Suite", TotalAmount = 5200m, Features = ["Private pool"] };
        var third = Card() with { CategoryCode = "OV", Name = "Ocean Villa", Level = "Club" };

        await StoreAsync(database, Result(Card(), second, third));

        await using var context = database.NewContext();
        var categories = await context
            .RoomCategories
            .OrderBy(category => category.Code)
            .ToListAsync();
        Assert.Equal(["BV", "OV"], categories.Select(category => category.Code));
        Assert.Equal("Beachfront Villa Suite", categories[0].Name);
        Assert.Equal(3, await context.RoomResults.CountAsync());
        Assert.Equal(2, await context.RoomResults.CountAsync(result => result.RoomCategoryId == categories[0].Id));
        Assert.Equal(2, await context.VocabularyValues.CountAsync(value => value.Kind == VocabularyKind.RoomLevel));
        Assert.Equal(1, await context.VocabularyValues.CountAsync(value => value.Kind == VocabularyKind.RoomFeature));
        Assert.Equal(3, await context.RoomResultFeatures.CountAsync());
    }



    [Theory]
    [InlineData(WorkStatus.Failed, "The page timed out.")]
    [InlineData(WorkStatus.NotAvailable, "The resort is closed for the season.")]
    public async Task StoreRoomsAsync_when_nothing_was_found_keeps_the_note_and_no_rooms(WorkStatus status, string note)
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result() with { Status = status, Note = note });

        await using var context = database.NewContext();
        var request = await context.SearchRequests.SingleAsync();
        Assert.Equal(status, request.Status);
        Assert.Equal(note, request.LastError);
        Assert.Equal(Hash, request.ResultSha256);
        Assert.Equal(Captured, request.CapturedUtc);
        Assert.Null(request.LeaseExpiresUtc);
        Assert.Empty(await context.RoomResults.ToListAsync());
        Assert.Empty(await context.RoomCategories.ToListAsync());
        Assert.Empty(await context.VocabularyValues.ToListAsync());
    }



    [Fact]
    public void MaxNoteLength_when_read_is_the_length_of_the_error_column()
    {
        Assert.Equal(ColumnLengths.ErrorText, RoomsToStore.MaxNoteLength);
    }



    private static async Task StoreAsync(TestDatabase database, RoomsToStore rooms)
    {
        await using var context = database.NewContext();

        await new RunStore(context).StoreRoomsAsync(rooms, CancellationToken.None);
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
            CapturedUtc = Captured,
            Rooms = cards,
        };
    }



    private static ScrapedRoom Card()
    {
        return new ScrapedRoom
        (
            "BV",
            "Beachfront Villa",
            " Butler ",
            4100.50m,
            IsSoldOut: false,
            RemainingRoomCount: 2,
            "Ocean",
            "Villa",
            ["Private pool"]
        );
    }



    private static Guid? IdOf(List<VocabularyValue> vocabulary, VocabularyKind kind, string text)
    {
        return vocabulary.Single(value => value.Kind == kind && string.Equals(value.Value, text, StringComparison.Ordinal)).Id;
    }



    private static RoomCategory Category
    (
        Guid id,
        Guid resort,
        string code,
        string name
    )
    {
        return new RoomCategory
        {
            Id = id,
            ResortId = resort,
            Code = code,
            Name = name,
            FirstSeenUtc = Leased.AddDays(-30),
            LastSeenUtc = Leased.AddDays(-30),
        };
    }



    private static VocabularyValue Value(Guid id, VocabularyKind kind, string text)
    {
        return new VocabularyValue
        {
            Id = id,
            Kind = kind,
            Value = text,
            FirstSeenUtc = Leased.AddDays(-30),
            LastSeenUtc = Leased.AddDays(-30),
        };
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Resorts.Add(Resort(Bay, "RES1"));
        seed.Resorts.Add(Resort(Cove, "RES2"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Leased });
        seed.Runs.Add(new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Failed, StartedUtc = Leased.AddDays(-3) });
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



    private static Resort Resort(Guid id, string code)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = "Example Bay Resort",
            Brand = Brand.Sandals,
            Island = "Example Island",
            FirstSeenUtc = Leased,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
