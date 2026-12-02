using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run notice store names the owner of a search and a resort, and makes an active search
/// inactive once its one-time window has passed (DESIGN §4). On SQLite.
/// </summary>
public sealed class RunNoticeStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Draft = Id(12);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadFactsAsync_when_searches_and_resorts_exist_gives_those_asked_for()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var facts = await new RunNoticeStore(context).ReadFactsAsync([Mine, Theirs, Id(99)], [Bay, Id(99)], CancellationToken.None);

        Assert.Equal([Mine, Theirs], facts.Searches.Keys.Order());
        Assert.Equal(Pat, facts.Searches[Mine].OwnerId);
        Assert.Equal("Mine", facts.Searches[Mine].Name);
        Assert.Equal(Kim, facts.Searches[Theirs].OwnerId);
        Assert.Equal("Theirs", facts.Searches[Theirs].Name);
        var resort = Assert.Single(facts.ResortNames);
        Assert.Equal(Bay, resort.Key);
        Assert.Equal("Example Bay Resort", resort.Value);
    }



    [Fact]
    public async Task ReadFactsAsync_when_nothing_is_asked_for_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var facts = await new RunNoticeStore(context).ReadFactsAsync([], [], CancellationToken.None);

        Assert.Empty(facts.Searches);
        Assert.Empty(facts.ResortNames);
    }



    [Fact]
    public async Task DeactivateAsync_when_a_search_is_active_makes_it_inactive_and_leaves_the_others()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            var count = await new RunNoticeStore(context).DeactivateAsync([Mine, Draft, Id(99)], CancellationToken.None);

            Assert.Equal(1, count);
        }

        await using var read = database.NewContext();
        var statuses = await read
            .SearchMatrices
            .ToDictionaryAsync(search => search.Id, search => search.Status);

        Assert.Equal(SearchStatus.Inactive, statuses[Mine]);
        Assert.Equal(SearchStatus.Active, statuses[Theirs]);
        Assert.Equal(SearchStatus.Draft, statuses[Draft]);
    }



    [Fact]
    public async Task DeactivateAsync_when_the_search_is_already_inactive_changes_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunNoticeStore(context);

        Assert.Equal(1, await store.DeactivateAsync([Mine], CancellationToken.None));
        Assert.Equal(0, await store.DeactivateAsync([Mine], CancellationToken.None));
        Assert.Equal(0, await store.DeactivateAsync([], CancellationToken.None));
    }



    [Fact]
    public async Task ReadFactsAsync_when_an_argument_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunNoticeStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("searchIds", () => store.ReadFactsAsync(null!, [], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("resortIds", () => store.ReadFactsAsync([], null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("searchIds", () => store.DeactivateAsync(null!, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_context_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new RunNoticeStore(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Pat, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now },
            new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now }
        );
        seed.SearchMatrices.AddRange
        (
            Search(Mine, Pat, "Mine", SearchStatus.Active),
            Search(Theirs, Kim, "Theirs", SearchStatus.Active),
            Search(Draft, Pat, "Draft", SearchStatus.Draft)
        );
        seed.Resorts.AddRange(Resort(Bay, "RES1", "Example Bay Resort"), Resort(Cove, "RES2", "Example Cove Resort"));
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search
    (
        Guid id,
        Guid ownerId,
        string name,
        SearchStatus status
    )
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = status,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2026, 10, 1),
            LastCheckIn = new DateOnly(2026, 10, 31),
            CreatedUtc = Now,
        };
    }



    private static Resort Resort(Guid id, string code, string name)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = name,
            Brand = Brand.Sandals,
            Island = "Example Island",
            FirstSeenUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
