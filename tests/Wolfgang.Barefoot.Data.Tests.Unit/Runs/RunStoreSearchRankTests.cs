using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// Equal run orders run in the order the searches were created (DESIGN §4; Barefoot#72): a new run
/// stores each lookup's search rank, and a claim hands out the lower rank first. On SQLite.
/// </summary>
public sealed class RunStoreSearchRankTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Earlier = Id(10);

    private static readonly Guid Later = Id(11);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task CreateAsync_when_two_searches_want_lookups_stores_the_rank_of_each()
    {
        await using var database = await SeededAsync();

        await CreateAsync
        (
            database,
            Expand(Earlier, Bay, CheckIn.AddDays(3)),
            Expand(Later, Cove, CheckIn)
        );

        await using var context = database.NewContext();
        Assert.Equal
        (
            [(Bay, 0), (Cove, 1)],
            (await context.SearchRequests.ToListAsync())
                .OrderBy(request => request.SearchRank)
                .Select(request => (request.ResortId, request.SearchRank))
        );
    }



    [Fact]
    public async Task ClaimLookupAsync_when_run_orders_are_equal_hands_out_the_earlier_search_before_an_earlier_check_in()
    {
        await using var database = await SeededAsync();
        var runId = await CreateAsync
        (
            database,
            Expand(Earlier, Bay, CheckIn.AddDays(3)),
            Expand(Later, Cove, CheckIn)
        );
        var claim = new WorkClaim(runId, "worker-1", Now, Now.AddMinutes(5));

        var first = await ClaimAsync(database, claim);
        var second = await ClaimAsync(database, claim);

        Assert.Equal(CheckIn.AddDays(3), first?.CheckIn);
        Assert.Equal(CheckIn, second?.CheckIn);
    }



    private static async Task<Guid> CreateAsync(TestDatabase database, params SearchToExpand[] searches)
    {
        await using var context = database.NewContext();

        return await new RunStore(context).CreateAsync
        (
            new NewRun
            {
                Trigger = "schedule",
                StartedUtc = Now,
                Searches = searches
                    .Select(search => new NewRunSearch(search.SearchId, search.Window.First, search.Window.Last, SkipReason: null))
                    .ToList(),
                Expansion = Expander.Expand(searches),
            },
            CancellationToken.None
        );
    }



    private static async Task<ClaimedLookup?> ClaimAsync(TestDatabase database, WorkClaim claim)
    {
        await using var context = database.NewContext();

        return await new RunStore(context).ClaimLookupAsync(claim, CancellationToken.None);
    }



    private static SearchToExpand Expand(Guid search, Guid resort, DateOnly checkIn)
    {
        return new SearchToExpand
        {
            SearchId = search,
            Resorts = [new ExpandResort(resort, Guid.Empty)],
            Window = new ResolvedWindow(checkIn, checkIn),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add(Search(Earlier, "Earlier"));
        seed.SearchMatrices.Add(Search(Later, "Later"));
        seed.Resorts.Add(Resort(Bay, "RES1"));
        seed.Resorts.Add(Resort(Cove, "RES2"));
        await seed.SaveChangesAsync();

        return database;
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



    private static Resort Resort(Guid id, string code)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = "Example Resort " + code,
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
