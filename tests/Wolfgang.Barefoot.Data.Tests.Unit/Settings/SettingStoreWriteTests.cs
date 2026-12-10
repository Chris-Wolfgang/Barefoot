using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Data.Settings;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Settings;

/// <summary>
/// An Admin's change of a stored setting (ADR 0011 §5), checked against the version they read, on
/// SQLite.
/// </summary>
public sealed class SettingStoreWriteTests
{
    private const string Key = "sample.one";

    private static readonly DateTimeOffset Noon = new(2026, 1, 14, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Admin = AppUser.UnassignedOid;



    [Fact]
    public async Task SaveAsync_when_nothing_is_stored_and_the_version_is_0_inserts_the_row_at_version_1()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.True(await new SettingStore(context).SaveAsync(Key, 0, "1", Admin, Noon, CancellationToken.None));

        Assert.Equal([new StoredSetting(Key, "1", 1, Noon, AppUser.UnassignedDisplayName)], await ReadAsync(database));
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task SaveAsync_when_the_version_is_the_stored_one_changes_the_row_and_raises_its_version()
    {
        await using var database = await TestDatabase.CreateAsync();
        var pat = await AddPersonAsync(database);
        await SeedAsync(database);
        await using var context = database.NewContext();

        Assert.True(await new SettingStore(context).SaveAsync(Key, 1, "2", pat, Noon.AddMinutes(1), CancellationToken.None));

        Assert.Equal([new StoredSetting(Key, "2", 2, Noon.AddMinutes(1), "Pat Example")], await ReadAsync(database));
    }



    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task SaveAsync_when_the_version_is_not_the_stored_one_stores_nothing(long version)
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedAsync(database);
        await using var context = database.NewContext();

        Assert.False(await new SettingStore(context).SaveAsync(Key, version, "2", Admin, Noon, CancellationToken.None));

        Assert.Equal("1", (await ReadAsync(database)).Single().Value);
    }



    [Fact]
    public async Task SaveAsync_when_nothing_is_stored_and_the_version_is_not_0_stores_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.False(await new SettingStore(context).SaveAsync(Key, 1, "2", Admin, Noon, CancellationToken.None));

        Assert.Empty(await ReadAsync(database));
    }



    [Fact]
    public async Task SaveAsync_when_someone_else_changes_the_row_before_the_save_stores_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedAsync(database);
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SettingStore(other).SaveAsync(Key, 1, "theirs", Admin, Noon.AddSeconds(1), CancellationToken.None);
            }
        );

        Assert.False(await new SettingStore(overtaken).SaveAsync(Key, 1, "mine", Admin, Noon.AddSeconds(2), CancellationToken.None));

        Assert.Equal(new StoredSetting(Key, "theirs", 2, Noon.AddSeconds(1), AppUser.UnassignedDisplayName), (await ReadAsync(database)).Single());
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task SaveAsync_when_someone_else_stores_the_first_value_before_the_save_stores_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SettingStore(other).SaveAsync(Key, 0, "theirs", Admin, Noon, CancellationToken.None);
            }
        );

        Assert.False(await new SettingStore(overtaken).SaveAsync(Key, 0, "mine", Admin, Noon, CancellationToken.None));

        Assert.Equal("theirs", (await ReadAsync(database)).Single().Value);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task SaveAsync_when_the_save_fails_for_another_reason_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        // Nobody with this id has signed in, so the foreign key refuses the row.
        await Assert.ThrowsAsync<DbUpdateException>
        (
            () => new SettingStore(context).SaveAsync(Key, 0, "1", Guid.NewGuid(), Noon, CancellationToken.None)
        );

        Assert.Empty(await ReadAsync(database));
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task RemoveAsync_when_nothing_is_stored_succeeds_only_at_version_0(long version, bool expected)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.Equal(expected, await new SettingStore(context).RemoveAsync(Key, version, CancellationToken.None));
    }



    [Fact]
    public async Task RemoveAsync_when_the_version_is_the_stored_one_removes_the_row()
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedAsync(database);
        await using var context = database.NewContext();

        Assert.True(await new SettingStore(context).RemoveAsync(Key, 1, CancellationToken.None));

        Assert.Empty(await ReadAsync(database));
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task RemoveAsync_when_the_version_is_not_the_stored_one_removes_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedAsync(database);
        await using var context = database.NewContext();

        Assert.False(await new SettingStore(context).RemoveAsync(Key, 2, CancellationToken.None));

        Assert.Single(await ReadAsync(database));
    }



    [Fact]
    public async Task RemoveAsync_when_someone_else_changes_the_row_before_the_delete_removes_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedAsync(database);
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SettingStore(other).SaveAsync(Key, 1, "theirs", Admin, Noon.AddSeconds(1), CancellationToken.None);
            }
        );

        Assert.False(await new SettingStore(overtaken).RemoveAsync(Key, 1, CancellationToken.None));

        Assert.Equal("theirs", (await ReadAsync(database)).Single().Value);
    }



    [Fact]
    public async Task SaveAsync_when_given_no_key_or_value_throws_and_RemoveAsync_with_no_key()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var store = new SettingStore(context);

        Assert.Equal("key", (await Assert.ThrowsAsync<ArgumentNullException>(() => store.SaveAsync(null!, 0, "1", Admin, Noon, CancellationToken.None))).ParamName);
        Assert.Equal("value", (await Assert.ThrowsAsync<ArgumentNullException>(() => store.SaveAsync(Key, 0, null!, Admin, Noon, CancellationToken.None))).ParamName);
        Assert.Equal("key", (await Assert.ThrowsAsync<ArgumentNullException>(() => store.RemoveAsync(null!, 0, CancellationToken.None))).ParamName);
    }



    private static async Task SeedAsync(TestDatabase database)
    {
        await using var context = database.NewContext();

        Assert.True(await new SettingStore(context).SaveAsync(Key, 0, "1", Admin, Noon, CancellationToken.None));
    }



    private static async Task<Guid> AddPersonAsync(TestDatabase database)
    {
        var oid = Guid.NewGuid();
        await using var context = database.NewContext();
        context.AppUsers.Add(new AppUser { Oid = oid, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Noon });
        await context.SaveChangesAsync();

        return oid;
    }



    private static async Task<IReadOnlyList<StoredSetting>> ReadAsync(TestDatabase database)
    {
        await using var context = database.NewContext();

        return await new SettingStore(context).ReadStoredAsync(CancellationToken.None);
    }
}
