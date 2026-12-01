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
