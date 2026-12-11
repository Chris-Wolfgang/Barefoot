using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRecipientStoreChangeTests
{
    private static readonly Guid Pat = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Kim = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private readonly InMemoryRecipientStore _store = new();



    [Fact]
    public async Task ChangeAsync_when_the_version_is_current_keeps_the_new_address_and_name_at_the_next_version()
    {
        var lee = await AddAsync(Pat, "lee@example.com");

        var write = await _store.ChangeAsync(lee.Id, 1, new NewRecipient(Pat, "lee@work.example.com", "Lee at work"), CancellationToken.None);

        var changed = new RecipientResponse(lee.Id, Pat, "lee@work.example.com", "Lee at work", Version: 2);
        Assert.Equal(new RecipientWrite(RecipientWriteOutcome.Done, changed), write);
        Assert.Equal([changed], await _store.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ChangeAsync_when_the_recipient_is_not_the_owners_or_is_stale_or_the_address_is_taken_changes_nothing()
    {
        var lee = await AddAsync(Pat, "lee@example.com");
        await AddAsync(Pat, "sam@example.com");

        Assert.Equal(RecipientWriteOutcome.NotFound, (await _store.ChangeAsync(lee.Id, 1, new NewRecipient(Kim, "x@example.com", "X"), CancellationToken.None)).Outcome);
        Assert.Equal(RecipientWriteOutcome.NotFound, (await _store.ChangeAsync(Guid.Empty, 1, new NewRecipient(Pat, "x@example.com", "X"), CancellationToken.None)).Outcome);
        Assert.Equal(RecipientWriteOutcome.Stale, (await _store.ChangeAsync(lee.Id, 2, new NewRecipient(Pat, "x@example.com", "X"), CancellationToken.None)).Outcome);
        Assert.Equal(RecipientWriteOutcome.AddressTaken, (await _store.ChangeAsync(lee.Id, 1, new NewRecipient(Pat, "sam@example.com", "X"), CancellationToken.None)).Outcome);
        Assert.Equal(["lee@example.com", "sam@example.com"], (await _store.ListAsync(Pat, CancellationToken.None)).Select(recipient => recipient.Address));
    }



    [Fact]
    public async Task ChangeAsync_when_the_address_is_its_own_keeps_the_new_name()
    {
        var lee = await AddAsync(Pat, "lee@example.com");

        var write = await _store.ChangeAsync(lee.Id, 1, new NewRecipient(Pat, "lee@example.com", "Lee E."), CancellationToken.None);

        Assert.Equal("Lee E.", write.Recipient!.DisplayName);
    }



    [Fact]
    public async Task RemoveAsync_when_the_version_is_current_forgets_the_recipient()
    {
        var lee = await AddAsync(Pat, "lee@example.com");

        Assert.Equal(RecipientWriteOutcome.Done, await _store.RemoveAsync(Pat, lee.Id, 1, CancellationToken.None));
        Assert.Empty(await _store.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task RemoveAsync_when_the_recipient_is_not_the_owners_or_is_stale_keeps_it()
    {
        var lee = await AddAsync(Pat, "lee@example.com");

        Assert.Equal(RecipientWriteOutcome.NotFound, await _store.RemoveAsync(Kim, lee.Id, 1, CancellationToken.None));
        Assert.Equal(RecipientWriteOutcome.Stale, await _store.RemoveAsync(Pat, lee.Id, 2, CancellationToken.None));
        Assert.Single(await _store.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ChangeAsync_when_cancelled_or_given_no_recipient_throws_and_RemoveAsync_when_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("recipient", () => _store.ChangeAsync(Guid.Empty, 1, null!, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.ChangeAsync(Guid.Empty, 1, new NewRecipient(Pat, "x@example.com", "X"), cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.RemoveAsync(Pat, Guid.Empty, 1, cancelled.Token));
    }



    private async Task<RecipientResponse> AddAsync(Guid ownerId, string address)
    {
        return (await _store.AddAsync(new NewRecipient(ownerId, address, "Someone"), CancellationToken.None))!;
    }
}
