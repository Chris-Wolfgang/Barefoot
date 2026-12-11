using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The recipient store changes a recipient, which every search naming it follows, and removes one,
/// with its search links (ADR 0006 §2; Barefoot#109, #122). On SQLite.
/// </summary>
public sealed class RecipientStoreChangeTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Sam = Id(10);

    private static readonly Guid Lee = Id(11);

    private static readonly Guid Winter = Id(20);

    private static readonly Guid Spring = Id(21);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ChangeAsync_when_the_version_is_current_stores_the_new_address_and_name_and_the_searches_follow()
    {
        await using var database = await SeededAsync();
        RecipientWrite write;

        await using (var context = database.NewContext())
        {
            write = await new RecipientStore(context).ChangeAsync(Lee, 1, new NewRecipient(Pat, "lee@work.example.com", "Lee at work"), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var stored = await check.Recipients.SingleAsync(recipient => recipient.Id == Lee);
        Assert.Equal(new RecipientWrite(RecipientWriteOutcome.Done, new RecipientResponse(Lee, Pat, "lee@work.example.com", "Lee at work", 2)), write);
        Assert.Equal(("lee@work.example.com", "Lee at work", 2L), (stored.Address, stored.DisplayName, stored.Version));
        Assert.Equal(2, await check.SearchRecipients.CountAsync(link => link.RecipientId == Lee));
    }



    [Fact]
    public async Task ChangeAsync_when_only_the_name_changes_keeps_the_address()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var write = await new RecipientStore(context).ChangeAsync(Lee, 1, new NewRecipient(Pat, "lee@example.com", "Lee E."), CancellationToken.None);

        Assert.Equal(RecipientWriteOutcome.Done, write.Outcome);
        Assert.Equal("Lee E.", write.Recipient!.DisplayName);
    }



    [Fact]
    public async Task ChangeAsync_when_the_recipient_is_another_owners_or_unknown_answers_not_found()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RecipientStore(context);

        Assert.Equal(new RecipientWrite(RecipientWriteOutcome.NotFound), await store.ChangeAsync(Lee, 1, new NewRecipient(Kim, "x@example.com", "X"), CancellationToken.None));
        Assert.Equal(new RecipientWrite(RecipientWriteOutcome.NotFound), await store.ChangeAsync(Id(99), 1, new NewRecipient(Pat, "x@example.com", "X"), CancellationToken.None));
    }



    [Fact]
    public async Task ChangeAsync_when_the_version_is_not_current_answers_stale_and_changes_nothing()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            Assert.Equal(new RecipientWrite(RecipientWriteOutcome.Stale), await new RecipientStore(context).ChangeAsync(Lee, 2, new NewRecipient(Pat, "x@example.com", "X"), CancellationToken.None));
        }

        await using var check = database.NewContext();
        Assert.Equal("lee@example.com", (await check.Recipients.SingleAsync(recipient => recipient.Id == Lee)).Address);
    }



    [Fact]
    public async Task ChangeAsync_when_another_recipient_of_the_owner_has_the_address_answers_taken()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var write = await new RecipientStore(context).ChangeAsync(Lee, 1, new NewRecipient(Pat, "sam@example.com", "Lee"), CancellationToken.None);

        Assert.Equal(new RecipientWrite(RecipientWriteOutcome.AddressTaken), write);
    }



    [Fact]
    public async Task ChangeAsync_when_another_owner_has_the_address_stores_it()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var write = await new RecipientStore(context).ChangeAsync(Lee, 1, new NewRecipient(Pat, "kim-friend@example.com", "Lee"), CancellationToken.None);

        Assert.Equal(RecipientWriteOutcome.Done, write.Outcome);
    }



    [Fact]
    public async Task ChangeAsync_when_the_recipient_changes_between_read_and_save_answers_stale()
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

        await using var check = database.NewContext();
        Assert.Equal(new RecipientWrite(RecipientWriteOutcome.Stale), write);
        Assert.Equal("lee@home.example.com", (await check.Recipients.SingleAsync(recipient => recipient.Id == Lee)).Address);
    }



    [Fact]
    public async Task ChangeAsync_when_another_recipient_takes_the_address_between_check_and_save_answers_taken()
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

        Assert.Equal(new RecipientWrite(RecipientWriteOutcome.AddressTaken), write);
    }



    [Fact]
    public async Task ChangeAsync_when_the_recipient_is_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("recipient", () => new RecipientStore(context).ChangeAsync(Lee, 1, null!, CancellationToken.None));
    }



    [Fact]
    public async Task RemoveAsync_when_the_version_is_current_removes_the_recipient_and_its_search_links_only()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            Assert.Equal(RecipientWriteOutcome.Done, await new RecipientStore(context).RemoveAsync(Pat, Lee, 1, CancellationToken.None));
        }

        await using var check = database.NewContext();
        Assert.Equal([Sam], await check.Recipients.Where(recipient => recipient.OwnerId == Pat).Select(recipient => recipient.Id).ToListAsync());
        Assert.Equal([Sam], await check.SearchRecipients.Select(link => link.RecipientId).ToListAsync());
        Assert.Equal(2, await check.SearchMatrices.CountAsync());
    }



    [Fact]
    public async Task RemoveAsync_when_the_recipient_is_another_owners_or_unknown_answers_not_found()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RecipientStore(context);

        Assert.Equal(RecipientWriteOutcome.NotFound, await store.RemoveAsync(Kim, Lee, 1, CancellationToken.None));
        Assert.Equal(RecipientWriteOutcome.NotFound, await store.RemoveAsync(Pat, Id(99), 1, CancellationToken.None));
    }



    [Fact]
    public async Task RemoveAsync_when_the_version_is_not_current_answers_stale_and_keeps_the_recipient()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            Assert.Equal(RecipientWriteOutcome.Stale, await new RecipientStore(context).RemoveAsync(Pat, Lee, 2, CancellationToken.None));
        }

        await using var check = database.NewContext();
        Assert.Equal(3, await check.SearchRecipients.CountAsync());
    }



    [Fact]
    public async Task RemoveAsync_when_the_recipient_changes_between_read_and_delete_answers_stale_and_keeps_it()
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

        var outcome = await new RecipientStore(overtaken).RemoveAsync(Pat, Lee, 1, CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(RecipientWriteOutcome.Stale, outcome);
        Assert.True(await check.Recipients.AnyAsync(recipient => recipient.Id == Lee));
        Assert.Equal(3, await check.SearchRecipients.CountAsync());
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange(User(Pat, "pat"), User(Kim, "kim"));
        seed.Recipients.AddRange
        (
            new Recipient { Id = Sam, OwnerId = Pat, Address = "sam@example.com", DisplayName = "Sam Example" },
            new Recipient { Id = Lee, OwnerId = Pat, Address = "lee@example.com", DisplayName = "Lee Example" },
            new Recipient { Id = Id(12), OwnerId = Kim, Address = "kim-friend@example.com", DisplayName = "Kim's friend" }
        );
        seed.SearchMatrices.AddRange(Search(Winter, "Winter week"), Search(Spring, "Spring week"));
        seed.SearchRecipients.AddRange
        (
            new SearchRecipient { Id = Id(30), SearchMatrixId = Winter, RecipientId = Lee },
            new SearchRecipient { Id = Id(31), SearchMatrixId = Spring, RecipientId = Lee },
            new SearchRecipient { Id = Id(32), SearchMatrixId = Winter, RecipientId = Sam }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static AppUser User(Guid id, string name)
    {
        return new AppUser { Oid = id, DisplayName = name, Email = name + "@example.com", LastSeenUtc = Now };
    }



    private static SearchMatrix Search(Guid id, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Pat,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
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
