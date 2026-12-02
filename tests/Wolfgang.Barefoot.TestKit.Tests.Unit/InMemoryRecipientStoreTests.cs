using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRecipientStoreTests
{
    private static readonly Guid Pat = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Kim = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private readonly InMemoryRecipientStore _store = new();



    [Fact]
    public async Task AddAsync_when_the_owner_does_not_have_the_address_keeps_it_and_gives_it_back()
    {
        var added = await _store.AddAsync(new NewRecipient(Pat, "lee@example.com", "Lee Example"), CancellationToken.None);

        Assert.NotNull(added);
        Assert.NotEqual(Guid.Empty, added.Id);
        Assert.Equal(Pat, added.OwnerId);
        Assert.Equal("lee@example.com", added.Address);
        Assert.Equal("Lee Example", added.DisplayName);
        Assert.Equal(1, added.Version);
        Assert.Same(added, Assert.Single(await _store.ListAsync(Pat, CancellationToken.None)));
    }



    [Fact]
    public async Task AddAsync_when_the_owner_already_has_the_address_keeps_nothing_more()
    {
        await _store.AddAsync(new NewRecipient(Pat, "lee@example.com", "Lee Example"), CancellationToken.None);

        Assert.Null(await _store.AddAsync(new NewRecipient(Pat, "lee@example.com", "Lee again"), CancellationToken.None));
        Assert.NotNull(await _store.AddAsync(new NewRecipient(Kim, "lee@example.com", "Lee at work"), CancellationToken.None));
        Assert.Equal(1, await _store.CountAsync(Pat, CancellationToken.None));
        Assert.Equal(1, await _store.CountAsync(Kim, CancellationToken.None));
    }



    [Fact]
    public async Task ListAsync_when_an_owner_has_several_gives_them_in_the_order_of_the_addresses()
    {
        await _store.AddAsync(new NewRecipient(Pat, "sam@example.com", "Sam Example"), CancellationToken.None);
        await _store.AddAsync(new NewRecipient(Pat, "lee@example.com", "Lee Example"), CancellationToken.None);
        await _store.AddAsync(new NewRecipient(Kim, "ann@example.com", "Ann Example"), CancellationToken.None);

        var listed = await _store.ListAsync(Pat, CancellationToken.None);

        Assert.Equal(["lee@example.com", "sam@example.com"], listed.Select(recipient => recipient.Address));
        Assert.Empty(await _store.ListAsync(Guid.Empty, CancellationToken.None));
    }



    [Fact]
    public async Task AddAsync_when_the_recipient_is_missing_or_a_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("recipient", () => _store.AddAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.AddAsync(new NewRecipient(Pat, "lee@example.com", "Lee Example"), cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListAsync(Pat, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.CountAsync(Pat, cancelled.Token));
    }
}
