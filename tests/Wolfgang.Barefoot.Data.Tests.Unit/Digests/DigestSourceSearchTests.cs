using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The digest source reads a search as one run took it: who its digest is for, what was looked
/// up, the digest filters by name, and the resorts with whether the run looked them up
/// (DESIGN §4 and §9). On SQLite.
/// </summary>
public sealed class DigestSourceSearchTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Other = Id(2);

    private static readonly Guid Full = Id(10);

    private static readonly Guid Plain = Id(11);

    private static readonly Guid NotRun = Id(12);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid HomeA = Id(31);

    private static readonly Guid HomeB = Id(32);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid FullPart = Id(50);

    private static readonly Guid PlainPart = Id(51);

    private static readonly Guid BayStay = Id(60);

    private static readonly Guid Club = Id(90);

    private static readonly Guid Butler = Id(91);

    private static readonly Guid Ocean = Id(92);

    private static readonly Guid Suite = Id(93);

    private static readonly Guid Tub = Id(94);

    private static readonly Guid Pool = Id(95);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadSearchAsync_when_the_search_is_part_of_the_run_says_who_the_digest_is_for()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var search = await new DigestSource(context).ReadSearchAsync(RunId, Full, CancellationToken.None);

        Assert.NotNull(search);
        Assert.Equal(Full, search.SearchId);
        Assert.Equal("Winter week", search.Name);
        Assert.Equal(Owner, search.OwnerId);
        Assert.Equal("pat@example.com", search.OwnerAddress);
        Assert.Equal(["lee@example.com", "Sam@example.com"], search.ExtraAddresses);
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_is_part_of_the_run_says_what_the_run_looked_up()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var search = await new DigestSource(context).ReadSearchAsync(RunId, Full, CancellationToken.None);

        Assert.NotNull(search);
        Assert.Equal(Now, search.RunStartedUtc);
        Assert.Equal(CheckIn, search.FirstCheckIn);
        Assert.Equal(CheckIn.AddDays(30), search.LastCheckIn);
        Assert.Null(search.SkipReason);
        Assert.Equal(7, search.NightCount);
        Assert.Equal(2, search.AdultCount);
        Assert.Equal(1, search.ChildCount);
        Assert.Equal(3, search.InfantCount);
        Assert.Equal(["AAA", "BBB"], search.DepartureAirportCodes);
        Assert.Equal(Cabin.Business, search.Cabin);
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_has_digest_filters_names_them_by_kind()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var search = await new DigestSource(context).ReadSearchAsync(RunId, Full, CancellationToken.None);

        Assert.NotNull(search);
        Assert.Equal([new NamedValue(Butler, "Butler"), new NamedValue(Club, "Club")], search.Levels);
        Assert.Equal([new NamedValue(Ocean, "ocean")], search.Views);
        Assert.Equal([new NamedValue(Suite, "suite")], search.Types);
        Assert.Equal([new NamedValue(Pool, "private pool"), new NamedValue(Tub, "Soaking tub")], search.RequiredFeatures);
        Assert.Equal(9000m, search.MaxTotalAmount);
        Assert.Equal(45, search.MaxDriveMinutes);
        Assert.Equal(570, search.MaxFlightMinutes);
        Assert.Equal(1, search.MaxStopCount);
    }



    [Fact]
    public async Task ReadSearchAsync_when_a_resort_had_no_lookups_in_the_run_says_it_was_not_looked_up()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var search = await new DigestSource(context).ReadSearchAsync(RunId, Full, CancellationToken.None);

        Assert.NotNull(search);
        Assert.Equal([Bay, Cove], search.Resorts.Select(resort => resort.Id));
        Assert.Equal(["RES1", "RES2"], search.Resorts.Select(resort => resort.Code));
        Assert.Equal(["Example Bay Resort", "Example Cove Resort"], search.Resorts.Select(resort => resort.Name));
        Assert.Equal(["Bay", null], search.Resorts.Select(resort => resort.ShortName));
        Assert.Equal([25, null], search.Resorts.Select(resort => resort.DriveMinutes));
        Assert.Equal([true, false], search.Resorts.Select(resort => resort.WasLookedUp));
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_owner_has_chosen_a_time_zone_gives_it_and_nothing_otherwise()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var source = new DigestSource(context);

        var zoned = await source.ReadSearchAsync(RunId, Full, CancellationToken.None);
        var unzoned = await source.ReadSearchAsync(RunId, Plain, CancellationToken.None);

        Assert.Equal("America/New_York", zoned!.OwnerTimeZoneId);
        Assert.Null(unzoned!.OwnerTimeZoneId);
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_has_no_flights_filters_or_extras_leaves_them_empty()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var search = await new DigestSource(context).ReadSearchAsync(RunId, Plain, CancellationToken.None);

        Assert.NotNull(search);
        Assert.Equal("other@example.com", search.OwnerAddress);
        Assert.Empty(search.ExtraAddresses);
        Assert.Equal("The check-in window has passed.", search.SkipReason);
        Assert.Empty(search.DepartureAirportCodes);
        Assert.Null(search.Cabin);
        Assert.Empty(search.Levels);
        Assert.Empty(search.Views);
        Assert.Empty(search.Types);
        Assert.Empty(search.RequiredFeatures);
        Assert.Null(search.MaxTotalAmount);
        Assert.Null(search.MaxDriveMinutes);
        Assert.Null(search.MaxFlightMinutes);
        Assert.Null(search.MaxStopCount);
        Assert.Equal(0, search.ChildCount);
        Assert.Equal(0, search.InfantCount);
        Assert.Empty(search.Resorts);
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_is_not_part_of_the_run_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var source = new DigestSource(context);

        Assert.Null(await source.ReadSearchAsync(RunId, NotRun, CancellationToken.None));
        Assert.Null(await source.ReadSearchAsync(Id(99), Full, CancellationToken.None));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", TimeZoneId = "America/New_York", LastSeenUtc = Now },
            new AppUser { Oid = Other, DisplayName = "Kim Example", Email = "other@example.com", LastSeenUtc = Now }
        );
        seed.Airports.AddRange(Airport(Gateway, "GGG"), Airport(HomeB, "BBB"), Airport(HomeA, "AAA"));
        seed.Resorts.AddRange
        (
            Resort(Cove, "RES2", "Example Cove Resort", shortName: null, driveMinutes: null),
            Resort(Bay, "RES1", "Example Bay Resort", "Bay", 25)
        );
        seed.SearchMatrices.AddRange(FullSearch(), Search(Plain, Other, "Plain"), Search(NotRun, Owner, "Not run"));
        seed.Recipients.AddRange
        (
            new Recipient { Id = Id(100), OwnerId = Owner, Address = "Sam@example.com", DisplayName = "Sam" },
            new Recipient { Id = Id(101), OwnerId = Owner, Address = "lee@example.com", DisplayName = "Lee" },
            new Recipient { Id = Id(102), OwnerId = Owner, Address = "unused@example.com", DisplayName = "Unused" }
        );
        seed.SearchRecipients.AddRange
        (
            new SearchRecipient { Id = Id(110), SearchMatrixId = Full, RecipientId = Id(100) },
            new SearchRecipient { Id = Id(111), SearchMatrixId = Full, RecipientId = Id(101) },
            new SearchRecipient { Id = Id(112), SearchMatrixId = NotRun, RecipientId = Id(102) }
        );
        seed.SearchDepartureAirports.AddRange
        (
            new SearchDepartureAirport { Id = Id(120), SearchMatrixId = Full, AirportId = HomeB },
            new SearchDepartureAirport { Id = Id(121), SearchMatrixId = Full, AirportId = HomeA },
            new SearchDepartureAirport { Id = Id(122), SearchMatrixId = Plain, AirportId = HomeA }
        );
        seed.SearchResorts.AddRange
        (
            new SearchResort { Id = Id(130), SearchMatrixId = Full, ResortId = Cove },
            new SearchResort { Id = Id(131), SearchMatrixId = Full, ResortId = Bay },
            new SearchResort { Id = Id(132), SearchMatrixId = NotRun, ResortId = Bay }
        );
        seed.VocabularyValues.AddRange
        (
            Value(Club, VocabularyKind.RoomLevel, "Club"),
            Value(Butler, VocabularyKind.RoomLevel, "Butler"),
            Value(Ocean, VocabularyKind.RoomView, "ocean"),
            Value(Suite, VocabularyKind.RoomType, "suite"),
            Value(Tub, VocabularyKind.RoomFeature, "Soaking tub"),
            Value(Pool, VocabularyKind.RoomFeature, "private pool")
        );
        seed.SearchRoomFilters.AddRange
        (
            new[] { Club, Butler, Ocean, Suite, Tub, Pool }
                .Select((valueId, index) => new SearchRoomFilter { Id = Id(140 + index), SearchMatrixId = Full, VocabularyValueId = valueId })
        );
        seed.SearchRoomFilters.Add(new SearchRoomFilter { Id = Id(150), SearchMatrixId = NotRun, VocabularyValueId = Club });
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.MatrixRuns.AddRange
        (
            Part(FullPart, Full, skipReason: null),
            Part(PlainPart, Plain, "The check-in window has passed.")
        );
        seed.SearchRequests.Add
        (
            new SearchRequest
            {
                Id = BayStay,
                RunId = RunId,
                ResortId = Bay,
                CheckIn = CheckIn,
                CheckOut = CheckIn.AddDays(7),
                AdultCount = 2,
                RunOrder = SearchDefinition.NormalRunOrder,
                Status = WorkStatus.Succeeded,
            }
        );
        seed.SearchItems.Add(new SearchItem { Id = Id(70), MatrixRunId = FullPart, SearchRequestId = BayStay });
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix FullSearch()
    {
        var search = Search(Full, Owner, "Winter week");
        search.ChildCount = 1;
        search.InfantCount = 3;
        search.IncludeFlights = true;
        search.Cabin = Cabin.Business;
        search.MaxTotalAmount = 9000m;
        search.MaxDriveMinutes = 45;
        search.MaxFlightMinutes = 570;
        search.MaxStopCount = 1;

        return search;
    }



    private static SearchMatrix Search(Guid id, Guid ownerId, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Beaches,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static MatrixRun Part(Guid id, Guid searchId, string? skipReason)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = RunId,
            SearchMatrixId = searchId,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(30),
            Stage = SearchRunStage.Downloaded,
            SkipReason = skipReason,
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



    private static Resort Resort
    (
        Guid id,
        string code,
        string name,
        string? shortName,
        int? driveMinutes
    )
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = name,
            ShortName = shortName,
            Brand = Brand.Beaches,
            Island = "Example Island",
            GatewayAirportId = Gateway,
            DriveMinutes = driveMinutes,
            FirstSeenUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
