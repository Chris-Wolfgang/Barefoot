using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The digest source reads every room a run found for a search: the rooms of each lookup the
/// search wanted, with the room's name and the names of its vocabulary values (DESIGN §8 and §9).
/// On SQLite.
/// </summary>
public sealed class DigestSourceRoomsTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid MyPart = Id(50);

    private static readonly Guid TheirPart = Id(51);

    private static readonly Guid OtherRunPart = Id(52);

    private static readonly Guid BayFirstDay = Id(60);

    private static readonly Guid BaySecondDay = Id(61);

    private static readonly Guid CoveFirstDay = Id(62);

    private static readonly Guid OtherRunRequest = Id(63);

    private static readonly Guid MyBayFirstDay = Id(70);

    private static readonly Guid MyBaySecondDay = Id(71);

    private static readonly Guid TheirBayFirstDay = Id(72);

    private static readonly Guid TheirCoveFirstDay = Id(73);

    private static readonly Guid Suite = Id(80);

    private static readonly Guid Villa = Id(81);

    private static readonly Guid CoveRoom = Id(82);

    private static readonly Guid Club = Id(90);

    private static readonly Guid Ocean = Id(91);

    private static readonly Guid SuiteType = Id(92);

    private static readonly Guid Tub = Id(93);

    private static readonly Guid Pool = Id(94);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadRoomsAsync_when_the_search_found_rooms_gives_each_with_its_stay_and_price()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(RunId, Mine, CancellationToken.None);

        var full = Assert.Single(rooms, room => room.RoomCategoryId == Suite);
        Assert.Equal(MyBayFirstDay, full.SearchItemId);
        Assert.Equal(Bay, full.ResortId);
        Assert.Equal(CheckIn, full.CheckIn);
        Assert.Equal(CheckIn.AddDays(7), full.CheckOut);
        Assert.Equal("Beachfront Suite", full.RoomName);
        Assert.False(full.IsSoldOut);
        Assert.Equal(4918.50m, full.TotalAmount);
        Assert.Equal(5404m, full.RegularAmount);
        Assert.Equal("7th night free", full.Promotion);
    }



    [Fact]
    public async Task ReadRoomsAsync_when_the_search_found_rooms_gives_each_its_stored_id_and_category_code()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(RunId, Mine, CancellationToken.None);

        var full = Assert.Single(rooms, room => room.RoomCategoryId == Suite);
        Assert.Equal(Id(100), full.RoomResultId);
        Assert.Equal("BFS", full.RoomCategoryCode);
    }



    [Fact]
    public async Task ReadRoomsAsync_when_a_room_carries_vocabulary_values_names_them()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(RunId, Mine, CancellationToken.None);

        var full = Assert.Single(rooms, room => room.RoomCategoryId == Suite);
        Assert.Equal(Club, full.Level?.Id);
        Assert.Equal("Club", full.Level?.Name);
        Assert.Equal(Ocean, full.View?.Id);
        Assert.Equal("ocean", full.View?.Name);
        Assert.Equal(SuiteType, full.Type?.Id);
        Assert.Equal("suite", full.Type?.Name);
        Assert.Equal([Pool, Tub], full.Features.Select(feature => feature.Id));
        Assert.Equal(["private pool", "Soaking tub"], full.Features.Select(feature => feature.Name));
    }



    [Fact]
    public async Task ReadRoomsAsync_when_a_room_carries_no_values_leaves_them_empty()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(RunId, Mine, CancellationToken.None);

        var bare = Assert.Single(rooms, room => room.CheckIn == CheckIn.AddDays(1));
        Assert.Equal(MyBaySecondDay, bare.SearchItemId);
        Assert.Null(bare.Level);
        Assert.Null(bare.View);
        Assert.Null(bare.Type);
        Assert.Empty(bare.Features);
        Assert.True(bare.IsSoldOut);
        Assert.Null(bare.TotalAmount);
        Assert.Null(bare.RegularAmount);
        Assert.Null(bare.Promotion);
    }



    [Fact]
    public async Task ReadRoomsAsync_when_the_search_found_several_rooms_orders_them_by_check_in_then_name()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(RunId, Mine, CancellationToken.None);

        Assert.Equal
        (
            [(CheckIn, "Beachfront Suite"), (CheckIn, "Garden Villa"), (CheckIn.AddDays(1), "Garden Villa")],
            rooms.Select(room => (room.CheckIn, room.RoomName))
        );
    }



    [Fact]
    public async Task ReadRoomsAsync_when_two_searches_share_a_lookup_gives_each_its_own_want()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(RunId, Theirs, CancellationToken.None);

        Assert.Equal(3, rooms.Count);
        Assert.Equal
        (
            [TheirBayFirstDay, TheirCoveFirstDay, TheirBayFirstDay],
            rooms.Select(room => room.SearchItemId)
        );
        Assert.Equal([Bay, Cove, Bay], rooms.Select(room => room.ResortId));
    }



    [Fact]
    public async Task ReadRoomsAsync_when_the_search_is_not_part_of_the_run_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var source = new DigestSource(context);

        Assert.Empty(await source.ReadRoomsAsync(RunId, Id(99), CancellationToken.None));
        Assert.Empty(await source.ReadRoomsAsync(Id(99), Mine, CancellationToken.None));
    }



    [Fact]
    public async Task ReadRoomsAsync_when_another_run_found_rooms_for_the_search_leaves_them_out()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new DigestSource(context).ReadRoomsAsync(OtherRunId, Mine, CancellationToken.None);

        var only = Assert.Single(rooms);
        Assert.Equal(CheckIn.AddDays(30), only.CheckIn);
    }



    [Fact]
    public void Constructor_when_the_context_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new DigestSource(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Mine, "Mine"), Search(Theirs, "Theirs"));
        seed.Resorts.AddRange(Resort(Bay, "RES1"), Resort(Cove, "RES2"));
        seed.Runs.AddRange(Run(RunId, RunStatus.InProgress), Run(OtherRunId, RunStatus.Complete));
        seed.MatrixRuns.AddRange(Part(MyPart, RunId, Mine), Part(TheirPart, RunId, Theirs), Part(OtherRunPart, OtherRunId, Mine));
        seed.SearchRequests.AddRange
        (
            Request(BayFirstDay, RunId, Bay, CheckIn),
            Request(BaySecondDay, RunId, Bay, CheckIn.AddDays(1)),
            Request(CoveFirstDay, RunId, Cove, CheckIn),
            Request(OtherRunRequest, OtherRunId, Bay, CheckIn.AddDays(30))
        );
        seed.SearchItems.AddRange
        (
            Item(MyBayFirstDay, MyPart, BayFirstDay),
            Item(MyBaySecondDay, MyPart, BaySecondDay),
            Item(TheirBayFirstDay, TheirPart, BayFirstDay),
            Item(TheirCoveFirstDay, TheirPart, CoveFirstDay),
            Item(Id(74), OtherRunPart, OtherRunRequest)
        );
        seed.RoomCategories.AddRange
        (
            Category(Suite, Bay, "BFS", "Beachfront Suite"),
            Category(Villa, Bay, "GV", "Garden Villa"),
            Category(CoveRoom, Cove, "CR", "Cove Room")
        );
        seed.VocabularyValues.AddRange
        (
            Value(Club, VocabularyKind.RoomLevel, "Club"),
            Value(Ocean, VocabularyKind.RoomView, "ocean"),
            Value(SuiteType, VocabularyKind.RoomType, "suite"),
            Value(Tub, VocabularyKind.RoomFeature, "Soaking tub"),
            Value(Pool, VocabularyKind.RoomFeature, "private pool")
        );
        seed.RoomResults.AddRange
        (
            new RoomResult
            {
                Id = Id(100),
                SearchRequestId = BayFirstDay,
                RoomCategoryId = Suite,
                RoomLevelId = Club,
                RoomViewId = Ocean,
                RoomTypeId = SuiteType,
                TotalAmount = 4918.50m,
                RegularAmount = 5404m,
                Promotion = "7th night free",
            },
            new RoomResult { Id = Id(101), SearchRequestId = BayFirstDay, RoomCategoryId = Villa, TotalAmount = 3000m },
            new RoomResult { Id = Id(102), SearchRequestId = BaySecondDay, RoomCategoryId = Villa, IsSoldOut = true },
            new RoomResult { Id = Id(103), SearchRequestId = CoveFirstDay, RoomCategoryId = CoveRoom, TotalAmount = 2000m },
            new RoomResult { Id = Id(104), SearchRequestId = OtherRunRequest, RoomCategoryId = Villa, TotalAmount = 3100m }
        );
        seed.RoomResultFeatures.AddRange
        (
            new RoomResultFeature { Id = Id(110), RoomResultId = Id(100), VocabularyValueId = Tub },
            new RoomResultFeature { Id = Id(111), RoomResultId = Id(100), VocabularyValueId = Pool }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Run Run(Guid id, RunStatus status)
    {
        return new Run { Id = id, Trigger = "schedule", Status = status, StartedUtc = Now };
    }



    private static MatrixRun Part(Guid id, Guid runId, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(1),
            Stage = SearchRunStage.Downloaded,
        };
    }



    private static SearchRequest Request
    (
        Guid id,
        Guid runId,
        Guid resortId,
        DateOnly checkIn
    )
    {
        return new SearchRequest
        {
            Id = id,
            RunId = runId,
            ResortId = resortId,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(7),
            AdultCount = 2,
            RunOrder = SearchDefinition.NormalRunOrder,
            Status = WorkStatus.Succeeded,
        };
    }



    private static SearchItem Item(Guid id, Guid partId, Guid requestId)
    {
        return new SearchItem { Id = id, MatrixRunId = partId, SearchRequestId = requestId };
    }



    private static RoomCategory Category
    (
        Guid id,
        Guid resortId,
        string code,
        string name
    )
    {
        return new RoomCategory
        {
            Id = id,
            ResortId = resortId,
            Code = code,
            Name = name,
            FirstSeenUtc = Now,
            LastSeenUtc = Now,
        };
    }



    private static VocabularyValue Value(Guid id, VocabularyKind kind, string text)
    {
        return new VocabularyValue
        {
            Id = id,
            Kind = kind,
            Value = text,
            FirstSeenUtc = Now,
            LastSeenUtc = Now,
        };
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



    private static SearchMatrix Search(Guid id, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
