using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The recipient store keeps each owner's address book (ADR 0006 §2). On SQLite.
/// </summary>
public sealed class RecipientStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Nobody = Id(3);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ListAsync_when_the_owner_has_recipients_gives_them_in_the_order_of_the_addresses()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var recipients = await new RecipientStore(context).ListAsync(Pat, CancellationToken.None);

        Assert.Equal(["lee@example.com", "sam@example.com"], recipients.Select(recipient => recipient.Address));
    }



    [Fact]
    public async Task ListAsync_when_a_recipient_is_listed_gives_it_as_stored()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var recipient = (await new RecipientStore(context).ListAsync(Pat, CancellationToken.None))[0];

        Assert.Equal(Id(11), recipient.Id);
        Assert.Equal(Pat, recipient.OwnerId);
        Assert.Equal("lee@example.com", recipient.Address);
        Assert.Equal("Lee Example", recipient.DisplayName);
        Assert.Equal(1, recipient.Version);
    }



    [Fact]
    public async Task ListAsync_when_another_owner_has_the_same_address_gives_each_their_own()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var recipient = Assert.Single(await new RecipientStore(context).ListAsync(Kim, CancellationToken.None));

        Assert.Equal(Id(12), recipient.Id);
        Assert.Equal("Lee at work", recipient.DisplayName);
    }



    [Fact]
    public async Task ListAsync_when_the_owner_has_none_or_is_not_known_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RecipientStore(context);

        Assert.Empty(await store.ListAsync(Nobody, CancellationToken.None));
        Assert.Empty(await store.ListAsync(Id(99), CancellationToken.None));
    }



    [Fact]
    public async Task CountAsync_when_asked_counts_the_recipients_of_that_owner_only()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RecipientStore(context);

        Assert.Equal(2, await store.CountAsync(Pat, CancellationToken.None));
        Assert.Equal(1, await store.CountAsync(Kim, CancellationToken.None));
        Assert.Equal(0, await store.CountAsync(Nobody, CancellationToken.None));
    }



    [Fact]
    public async Task AddAsync_when_the_owner_does_not_have_the_address_stores_it_and_gives_it_back()
    {
        await using var database = await SeededAsync();
        RecipientResponse? added;

        await using (var context = database.NewContext())
        {
            added = await new RecipientStore(context).AddAsync(new NewRecipient(Kim, "sam@example.com", "Sam Example"), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var listed = await new RecipientStore(check).ListAsync(Kim, CancellationToken.None);
        Assert.NotNull(added);
        Assert.NotEqual(Guid.Empty, added.Id);
        Assert.Equal(Kim, added.OwnerId);
        Assert.Equal("sam@example.com", added.Address);
        Assert.Equal("Sam Example", added.DisplayName);
        Assert.Equal(1, added.Version);
        Assert.Equal([Id(12), added.Id], listed.Select(recipient => recipient.Id));
    }



    [Fact]
    public async Task AddAsync_when_the_owner_already_has_the_address_stores_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RecipientStore(context);

        Assert.Null(await store.AddAsync(new NewRecipient(Pat, "lee@example.com", "Lee again"), CancellationToken.None));
        Assert.Equal(2, await store.CountAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task AddAsync_when_the_same_address_is_added_at_the_same_moment_answers_the_second_as_taken()
    {
        await using var database = await SeededAsync();
        var recipient = new NewRecipient(Kim, "sam@example.com", "Sam Example");
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new RecipientStore(other).AddAsync(recipient, CancellationToken.None);
            }
        );

        var added = await new RecipientStore(overtaken).AddAsync(recipient, CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Null(added);
        Assert.Equal(2, await new RecipientStore(check).CountAsync(Kim, CancellationToken.None));
    }



    [Fact]
    public async Task AddAsync_when_the_database_refuses_for_another_reason_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<DbUpdateException>
        (
            () => new RecipientStore(context).AddAsync(new NewRecipient(Id(99), "sam@example.com", "Sam Example"), CancellationToken.None)
        );
    }



    [Fact]
    public async Task AddAsync_when_the_recipient_is_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("recipient", () => new RecipientStore(context).AddAsync(null!, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_database_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new RecipientStore(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange(User(Pat, "pat"), User(Kim, "kim"), User(Nobody, "nobody"));
        seed.Recipients.AddRange
        (
            new Recipient { Id = Id(10), OwnerId = Pat, Address = "sam@example.com", DisplayName = "Sam Example" },
            new Recipient { Id = Id(11), OwnerId = Pat, Address = "lee@example.com", DisplayName = "Lee Example" },
            new Recipient { Id = Id(12), OwnerId = Kim, Address = "lee@example.com", DisplayName = "Lee at work" }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static AppUser User(Guid id, string name)
    {
        return new AppUser { Oid = id, DisplayName = name, Email = name + "@example.com", LastSeenUtc = Now };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
