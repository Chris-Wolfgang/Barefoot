using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// When the database refuses a recipient write, the store forgets what it was about to write, so
/// the same context can be used again, and a refusal it does not understand goes on (ADR 0006 §2;
/// Barefoot#109, #122). On SQLite.
/// </summary>
public sealed class RecipientStoreRefusalTests
{
    private static readonly Guid Pat = Guid.Parse("78000000-0000-4000-8000-000000000001");

    private static readonly Guid Lee = Guid.Parse("78000000-0000-4000-8000-000000000011");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task AddAsync_when_the_same_address_is_added_at_the_same_moment_leaves_nothing_tracked()
    {
        await using var database = await SeededAsync();
        var recipient = new NewRecipient(Pat, "sam@example.com", "Sam Example");
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new RecipientStore(other).AddAsync(recipient, CancellationToken.None);
            }
        );

        Assert.Null(await new RecipientStore(overtaken).AddAsync(recipient, CancellationToken.None));
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task ChangeAsync_when_the_recipient_changes_between_read_and_save_leaves_nothing_tracked()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new RecipientStore(other).ChangeAsync(Lee, 1, new NewRecipient(Pat, "lee@home.example.com", "Lee at home"), CancellationToken.None);
            }
        );

        var write = await new RecipientStore(overtaken).ChangeAsync(Lee, 1, new NewRecipient(Pat, "lee@work.example.com", "Lee at work"), CancellationToken.None);

        Assert.Equal(RecipientWriteOutcome.Stale, write.Outcome);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task ChangeAsync_when_another_recipient_takes_the_address_between_check_and_save_leaves_nothing_tracked()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new RecipientStore(other).AddAsync(new NewRecipient(Pat, "lee@work.example.com", "Someone"), CancellationToken.None);
            }
        );

        var write = await new RecipientStore(overtaken).ChangeAsync(Lee, 1, new NewRecipient(Pat, "lee@work.example.com", "Lee at work"), CancellationToken.None);

        Assert.Equal(RecipientWriteOutcome.AddressTaken, write.Outcome);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task ChangeAsync_when_the_database_refuses_for_another_reason_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        await context.Database.ExecuteSqlAsync($"CREATE TRIGGER refuse_recipient_change BEFORE UPDATE ON recipient BEGIN SELECT RAISE(ABORT, 'refused'); END");

        await Assert.ThrowsAsync<DbUpdateException>
        (
            () => new RecipientStore(context).ChangeAsync(Lee, 1, new NewRecipient(Pat, "lee@work.example.com", "Lee at work"), CancellationToken.None)
        );
    }



    [Fact]
    public async Task RemoveAsync_when_the_recipient_changes_between_read_and_delete_leaves_nothing_tracked()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new RecipientStore(other).ChangeAsync(Lee, 1, new NewRecipient(Pat, "lee@home.example.com", "Lee at home"), CancellationToken.None);
            }
        );

        Assert.Equal(RecipientWriteOutcome.Stale, await new RecipientStore(overtaken).RemoveAsync(Pat, Lee, 1, CancellationToken.None));
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Pat, DisplayName = "pat", Email = "pat@example.com", LastSeenUtc = Now });
        seed.Recipients.Add(new Recipient { Id = Lee, OwnerId = Pat, Address = "lee@example.com", DisplayName = "Lee Example" });
        await seed.SaveChangesAsync();

        return database;
    }
}
