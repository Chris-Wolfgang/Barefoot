using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// A cursor of the list of searches belongs to the filter it was issued under (Barefoot#133).
/// </summary>
public sealed class SearchBookCursorFilterTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid Airport = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Visibility Mine = Visibility.OnlyOf(Pat);

    private static readonly SearchFilter Narrowed = new(Find: "trip");

    private readonly SearchBook _book;



    public SearchBookCursorFilterTests()
    {
        var store = new InMemorySearchStore();
        var users = new InMemoryUserStore();

        store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        store.HoldAirport(Airport, "XAA", "Example Field");
        users.Put(Owner());
        _book = new SearchBook(store, users, TestClock.Create());
    }



    public static TheoryData<SearchFilter> OtherFilters => new()
    {
        new SearchFilter(),
        new SearchFilter(Find: "spring"),
        new SearchFilter(Status: SearchStatus.Draft, Find: "trip"),
        new SearchFilter(Find: "trip", OwnerId: Pat),
    };



    [Fact]
    public async Task ListAsync_when_the_cursor_has_the_same_filter_accepts_it()
    {
        await CreateAsync();

        var first = await _book.ListAsync(Mine, Narrowed, new PageRequest(Size: 1), CancellationToken.None);
        var second = await _book.ListAsync(Mine, Narrowed, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None);

        Assert.Equal(["Winter trip"], second.Items.Select(search => search.Definition.Name));
        Assert.Equal(2, second.TotalCount);
    }



    [Theory]
    [MemberData(nameof(OtherFilters))]
    public async Task ListAsync_when_the_cursor_has_another_filter_refuses_it(SearchFilter other)
    {
        await CreateAsync();
        var first = await _book.ListAsync(Mine, Narrowed, new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.ListAsync(Mine, other, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    private async Task CreateAsync()
    {
        await _book.CreateAsync(Pat, Definition("Autumn trip"), Mine, CancellationToken.None);
        await _book.CreateAsync(Pat, Definition("Spring"), Mine, CancellationToken.None);
        await _book.CreateAsync(Pat, Definition("Winter trip"), Mine, CancellationToken.None);
    }



    private static SearchDefinition Definition(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Beaches,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 20),
            IncludeFlights = true,
            Cabin = Cabin.Economy,
            DepartureAirportIds = [Airport],
            MaxFlightMinutes = 480,
            MaxStopCount = 1,
        };
    }



    private static StoredUser Owner()
    {
        return new StoredUser
        {
            Oid = Pat,
            DisplayName = "Example",
            Email = "someone@example.com",
            Role = UserRole.Editor,
            LastSeenUtc = TestClock.DefaultStart,
            DisclaimerVersionAccepted = Terms.CurrentVersion,
            DefaultAdultCount = 3,
            DefaultChildCount = 1,
            DefaultInfantCount = 1,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }
}
