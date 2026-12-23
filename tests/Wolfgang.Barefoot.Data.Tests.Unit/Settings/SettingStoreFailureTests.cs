using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Settings;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Settings;

/// <summary>
/// A change of a stored setting that fails for a reason other than a lost race is not answered as
/// a lost race (Barefoot#907), on SQLite.
/// </summary>
public sealed class SettingStoreFailureTests
{
    private const string Key = "sample.one";

    private static readonly DateTimeOffset Noon = new(2026, 1, 14, 12, 0, 0, TimeSpan.Zero);



    [Fact]
    public async Task SaveAsync_when_an_update_fails_for_another_reason_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedAsync(database);
        await using var context = database.NewContext();

        // Nobody with this id has signed in, so the foreign key refuses the change.
        await Assert.ThrowsAsync<DbUpdateException>
        (
            () => new SettingStore(context).SaveAsync(Key, 1, "2", Guid.NewGuid(), Noon.AddMinutes(1), CancellationToken.None)
        );

        Assert.Equal("1", (await ReadValueAsync(database)).Single());
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task RemoveAsync_when_the_delete_fails_for_another_reason_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedAsync(database);
        await using var context = database.NewContextThatIsOvertaken
        (
            _ => throw new DbUpdateException("The change could not be committed.")
        );

        await Assert.ThrowsAsync<DbUpdateException>
        (
            () => new SettingStore(context).RemoveAsync(Key, 1, CancellationToken.None)
        );

        Assert.Equal("1", (await ReadValueAsync(database)).Single());
        Assert.Empty(context.ChangeTracker.Entries());
    }



    private static async Task SeedAsync(TestDatabase database)
    {
        await using var context = database.NewContext();

        Assert.True(await new SettingStore(context).SaveAsync(Key, 0, "1", AppUser.UnassignedOid, Noon, CancellationToken.None));
    }



    private static async Task<IReadOnlyList<string>> ReadValueAsync(TestDatabase database)
    {
        await using var context = database.NewContext();

        return (await new SettingStore(context).ReadAllAsync(CancellationToken.None)).Values.ToList();
    }
}
