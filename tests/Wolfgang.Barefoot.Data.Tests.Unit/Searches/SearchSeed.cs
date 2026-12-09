using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// A database with two owners and their searches, and the resorts, airports, room values and
/// recipients the searches name, for the tests of the search store.
/// </summary>
internal static class SearchSeed
{
    public static readonly Guid Pat = Id(1);

    public static readonly Guid Kim = Id(2);

    public static readonly Guid AlphaResort = Id(10);

    public static readonly Guid BetaResort = Id(11);

    public static readonly Guid FirstAirport = Id(20);

    public static readonly Guid SecondAirport = Id(21);

    public static readonly Guid Club = Id(30);

    public static readonly Guid Oceanview = Id(31);

    public static readonly Guid Suite = Id(32);

    public static readonly Guid Pool = Id(33);

    public static readonly Guid Butler = Id(34);

    public static readonly Guid PatsLee = Id(40);

    public static readonly Guid PatsSam = Id(41);

    public static readonly Guid KimsLee = Id(42);

    /// <summary>Pat's Active search, with flights, every kind of filter and two recipients.</summary>
    public static readonly Guid PatsWinter = Id(100);

    /// <summary>Pat's Draft, without flights.</summary>
    public static readonly Guid PatsAutumn = Id(101);

    /// <summary>Pat's Inactive search, whose row holds flight values although flights are off.</summary>
    public static readonly Guid PatsSpring = Id(102);

    /// <summary>Kim's Inactive search, with the same name as Pat's Active one.</summary>
    public static readonly Guid KimsWinter = Id(103);

    public static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    public static async Task<TestDatabase> CreateAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange(User(Pat, "pat"), User(Kim, "kim"));
        seed.Resorts.AddRange
        (
            Resort(AlphaResort, "AAR", "Alpha Example Resort", "Alpha"),
            Resort(BetaResort, "BBR", "Beta Example Resort", shortName: null)
        );
        seed.Airports.AddRange
        (
            Airport(FirstAirport, "XAA", "First Example Field", "Exampleton"),
            Airport(SecondAirport, "XBB", "Second Example Field", "Sampleville")
        );
        seed.VocabularyValues.AddRange
        (
            Value(Club, VocabularyKind.RoomLevel, "Club"),
            Value(Butler, VocabularyKind.RoomLevel, "Butler"),
            Value(Oceanview, VocabularyKind.RoomView, "Oceanview"),
            Value(Suite, VocabularyKind.RoomType, "Suite"),
            Value(Pool, VocabularyKind.RoomFeature, "Private pool")
        );
        seed.Recipients.AddRange
        (
            new Recipient { Id = PatsLee, OwnerId = Pat, Address = "lee@example.com", DisplayName = "Lee" },
            new Recipient { Id = PatsSam, OwnerId = Pat, Address = "sam@example.com", DisplayName = "Sam" },
            new Recipient { Id = KimsLee, OwnerId = Kim, Address = "lee@example.com", DisplayName = "Lee" }
        );
        seed.SearchMatrices.AddRange
        (
            Search(PatsWinter, Pat, "Winter trip", SearchStatus.Active, search =>
            {
                search.IncludeFlights = true;
                search.Cabin = Cabin.PremiumEconomy;
                search.MaxTotalAmount = 9000.50m;
                search.MaxDriveMinutes = 90;
                search.MaxFlightMinutes = 480;
                search.MaxStopCount = 1;
                search.RunOrder = 75;
                search.ChildCount = 1;
                search.InfantCount = 1;
            }),
            Search(PatsAutumn, Pat, "autumn getaway", SearchStatus.Draft, search =>
            {
                search.WindowKind = WindowKind.OneTime;
                search.RecurringFirstMonth = null;
                search.RecurringFirstDay = null;
                search.RecurringLastMonth = null;
                search.RecurringLastDay = null;
                search.FirstCheckIn = new DateOnly(2027, 9, 1);
                search.LastCheckIn = new DateOnly(2027, 9, 30);
            }),
            Search(PatsSpring, Pat, "Spring", SearchStatus.Inactive, search =>
            {
                search.Cabin = Cabin.First;
                search.MaxFlightMinutes = 300;
                search.MaxStopCount = 0;
            }),
            Search(KimsWinter, Kim, "WINTER TRIP", SearchStatus.Inactive, _ => { })
        );
        seed.SearchResorts.AddRange
        (
            new SearchResort { Id = Id(200), SearchMatrixId = PatsWinter, ResortId = BetaResort },
            new SearchResort { Id = Id(201), SearchMatrixId = PatsWinter, ResortId = AlphaResort },
            new SearchResort { Id = Id(202), SearchMatrixId = PatsAutumn, ResortId = BetaResort },
            new SearchResort { Id = Id(203), SearchMatrixId = PatsSpring, ResortId = BetaResort },
            new SearchResort { Id = Id(204), SearchMatrixId = KimsWinter, ResortId = BetaResort }
        );
        seed.SearchDepartureAirports.AddRange
        (
            new SearchDepartureAirport { Id = Id(210), SearchMatrixId = PatsWinter, AirportId = SecondAirport },
            new SearchDepartureAirport { Id = Id(211), SearchMatrixId = PatsWinter, AirportId = FirstAirport },
            new SearchDepartureAirport { Id = Id(212), SearchMatrixId = PatsSpring, AirportId = FirstAirport }
        );
        seed.SearchRoomFilters.AddRange
        (
            new SearchRoomFilter { Id = Id(220), SearchMatrixId = PatsWinter, VocabularyValueId = Club },
            new SearchRoomFilter { Id = Id(221), SearchMatrixId = PatsWinter, VocabularyValueId = Butler },
            new SearchRoomFilter { Id = Id(222), SearchMatrixId = PatsWinter, VocabularyValueId = Oceanview },
            new SearchRoomFilter { Id = Id(223), SearchMatrixId = PatsWinter, VocabularyValueId = Suite },
            new SearchRoomFilter { Id = Id(224), SearchMatrixId = PatsWinter, VocabularyValueId = Pool }
        );
        seed.SearchRecipients.AddRange
        (
            new SearchRecipient { Id = Id(230), SearchMatrixId = PatsWinter, RecipientId = PatsSam },
            new SearchRecipient { Id = Id(231), SearchMatrixId = PatsWinter, RecipientId = PatsLee }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    public static PageQuery Query
    (
        int size = 25,
        string? sort = null,
        string? after = null,
        string? before = null
    )
    {
        var request = new PageRequest(after, before, sort, size);

        Assert.True(PageQuery.TryResolve(request, SearchLists.Fields, SearchLists.ByName, out var query));

        return query;
    }



    public static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }



    private static SearchMatrix Search
    (
        Guid id,
        Guid ownerId,
        string name,
        SearchStatus status,
        Action<SearchMatrix> change
    )
    {
        var search = new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Beaches,
            Status = status,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            RecurringFirstMonth = 12,
            RecurringFirstDay = 20,
            RecurringLastMonth = 1,
            RecurringLastDay = 5,
            CreatedUtc = Now,
        };

        change(search);

        return search;
    }



    private static AppUser User(Guid id, string name)
    {
        return new AppUser { Oid = id, DisplayName = name, Email = name + "@example.com", LastSeenUtc = Now, DefaultAdultCount = 2 };
    }



    private static Resort Resort
    (
        Guid id,
        string code,
        string name,
        string? shortName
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
            FirstSeenUtc = Now,
        };
    }



    private static Airport Airport
    (
        Guid id,
        string code,
        string name,
        string city
    )
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = name,
            City = city,
            Country = "Exampleland",
            IsDeparture = true,
            FirstSeenUtc = Now,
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
}
