using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Tests.Unit;

/// <summary>
/// The predicates of <see cref="Visibility"/> are carried to the database: the rows of other owners
/// are never read (Barefoot#60). On SQLite.
/// </summary>
public sealed class VisibilityQueryTests
{
    private static readonly Guid Me = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Other = Guid.Parse("7b8293a4-b5c6-4d7e-a8f0-91a2b3c4d5e6");

    private static readonly DateTimeOffset Instant = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task Searches_when_the_value_is_of_one_owner_filters_in_the_database()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var mine = context.SearchMatrices.Where(Visibility.OnlyOf(Me).Searches());

        var names = await mine.Select(search => search.Name).ToListAsync();

        Assert.Equal(["Mine"], names);
        Assert.Contains("\"owner_id\" = @", mine.ToQueryString(), StringComparison.Ordinal);
    }



    [Fact]
    public async Task Searches_when_the_value_is_of_every_owner_reads_them_all()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var names = await context
            .SearchMatrices
            .Where(Visibility.EveryOwner.Searches())
            .OrderBy(search => search.Name)
            .Select(search => search.Name)
            .ToListAsync();

        Assert.Equal(["Mine", "Theirs"], names);
    }



    [Fact]
    public async Task Searches_when_nobody_set_the_value_reads_none()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Empty(await context.SearchMatrices.Where(Visibility.Nothing.Searches()).ToListAsync());
    }



    [Fact]
    public async Task Recipients_when_the_value_is_of_one_owner_filters_in_the_database()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var theirs = context.Recipients.Where(Visibility.OnlyOf(Other).Recipients());

        var addresses = await theirs.Select(recipient => recipient.Address).ToListAsync();

        Assert.Equal(["lee@example.com"], addresses);
        Assert.Contains("\"owner_id\" = @", theirs.ToQueryString(), StringComparison.Ordinal);
    }



    [Fact]
    public async Task Recipients_when_the_value_is_of_every_owner_or_of_nobody_reads_all_or_none()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Equal(2, await context.Recipients.CountAsync(Visibility.EveryOwner.Recipients()));
        Assert.Equal(0, await context.Recipients.CountAsync(Visibility.Nothing.Recipients()));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var context = database.NewContext();
        context.AppUsers.Add(new AppUser { Oid = Me, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Instant });
        context.AppUsers.Add(new AppUser { Oid = Other, DisplayName = "Lee Example", Email = "lee@example.com", LastSeenUtc = Instant });
        context.SearchMatrices.Add(Search(Me, "Mine"));
        context.SearchMatrices.Add(Search(Other, "Theirs"));
        context.Recipients.Add(new Recipient { Id = Guid.NewGuid(), OwnerId = Me, Address = "pat@example.com", DisplayName = "Pat Example" });
        context.Recipients.Add(new Recipient { Id = Guid.NewGuid(), OwnerId = Other, Address = "lee@example.com", DisplayName = "Lee Example" });
        await context.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search(Guid owner, string name)
    {
        return new SearchMatrix
        {
            Id = Guid.NewGuid(),
            OwnerId = owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Instant,
        };
    }
}
