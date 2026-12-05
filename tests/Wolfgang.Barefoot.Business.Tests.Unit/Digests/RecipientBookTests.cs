using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class RecipientBookTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private readonly InMemoryRecipientStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly InMemoryUserStore _users = new();

    private readonly RecipientBook _book;



    public RecipientBookTests()
    {
        _users.Put
        (
            new StoredUser
            {
                Oid = Pat,
                DisplayName = "Pat Example",
                Email = "Pat@Example.com",
                Role = UserRole.Editor,
                LastSeenUtc = new DateTimeOffset(2026, 11, 3, 12, 0, 0, TimeSpan.Zero),
                DefaultAdultCount = 2,
                DefaultChildCount = 0,
                DefaultInfantCount = 0,
                Version = 1,
                ActiveSearchCount = 0,
            }
        );
        _book = new RecipientBook(_store, _settings, _users);
    }



    [Fact]
    public async Task CreateAsync_when_the_entry_is_good_stores_it_as_normalised_and_gives_it_back()
    {
        var added = await _book.CreateAsync(Pat, new RecipientRequest(" Lee@Example.com ", " Lee Example "), CancellationToken.None);

        Assert.Equal(Pat, added.OwnerId);
        Assert.Equal("lee@example.com", added.Address);
        Assert.Equal("Lee Example", added.DisplayName);
        Assert.Equal(added, Assert.Single(await _book.ListAsync(Pat, CancellationToken.None)));
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_already_has_the_address_in_another_case_is_refused_as_taken()
    {
        await _book.CreateAsync(Pat, new RecipientRequest("lee@example.com", "Lee Example"), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.CreateAsync(Pat, new RecipientRequest("LEE@example.com", "Lee again"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.AddressTaken, refused.Code);
        Assert.Contains("lee@example.com", refused.Message, StringComparison.Ordinal);
        Assert.Single(await _book.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_the_address_is_the_one_the_owner_signs_in_with_is_refused_and_stores_nothing()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.CreateAsync(Pat, new RecipientRequest(" pat@example.COM ", "Me again"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.OwnAddress, refused.Code);
        Assert.Empty(await _book.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_the_address_is_the_one_another_owner_signs_in_with_stores_it()
    {
        var added = await _book.CreateAsync(Kim, new RecipientRequest("pat@example.com", "Pat Example"), CancellationToken.None);

        Assert.Equal("pat@example.com", added.Address);
    }



    [Fact]
    public async Task CreateAsync_when_another_owner_has_the_address_stores_it()
    {
        await _book.CreateAsync(Pat, new RecipientRequest("lee@example.com", "Lee Example"), CancellationToken.None);

        var added = await _book.CreateAsync(Kim, new RecipientRequest("lee@example.com", "Lee at work"), CancellationToken.None);

        Assert.Equal(Kim, added.OwnerId);
    }



    [Fact]
    public async Task CreateAsync_when_the_address_book_is_full_is_refused_and_stores_nothing()
    {
        _settings.Set(DigestSettings.MaxRecipientsPerOwner, 2);
        await _book.CreateAsync(Pat, new RecipientRequest("ann@example.com", "Ann Example"), CancellationToken.None);
        await _book.CreateAsync(Pat, new RecipientRequest("lee@example.com", "Lee Example"), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.CreateAsync(Pat, new RecipientRequest("sam@example.com", "Sam Example"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.LimitReached, refused.Code);
        Assert.Contains("2", refused.Message, StringComparison.Ordinal);
        Assert.Equal(2, (await _book.ListAsync(Pat, CancellationToken.None)).Count);
        Assert.NotNull(await _book.CreateAsync(Kim, new RecipientRequest("sam@example.com", "Sam Example"), CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_the_limit_is_the_default_takes_five_and_refuses_the_sixth()
    {
        foreach (var name in new[] { "a", "b", "c", "d", "e" })
        {
            await _book.CreateAsync(Pat, new RecipientRequest(name + "@example.com", name), CancellationToken.None);
        }

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.CreateAsync(Pat, new RecipientRequest("f@example.com", "f"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.LimitReached, refused.Code);
    }



    [Fact]
    public async Task CreateAsync_when_the_entry_is_not_valid_is_refused_before_anything_is_read()
    {
        _settings.Set(DigestSettings.MaxRecipientsPerOwner, 0);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.CreateAsync(Pat, new RecipientRequest("not an address", "Lee Example"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.AddressInvalid, refused.Code);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new RecipientBook(null!, _settings, _users));
        Assert.Throws<ArgumentNullException>("settings", () => new RecipientBook(_store, null!, _users));
        Assert.Throws<ArgumentNullException>("users", () => new RecipientBook(_store, _settings, null!));
    }
}
