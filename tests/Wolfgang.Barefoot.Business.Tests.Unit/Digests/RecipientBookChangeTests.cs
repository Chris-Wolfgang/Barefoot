using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>Changing and removing a recipient of an address book (Barefoot#109, #122).</summary>
public sealed class RecipientBookChangeTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private readonly InMemoryRecipientStore _store = new();

    private readonly RecipientBook _book;



    public RecipientBookChangeTests()
    {
        var users = new InMemoryUserStore();

        users.Put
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
        _book = new RecipientBook(_store, new InMemorySettings(), users);
    }



    [Fact]
    public async Task UpdateAsync_when_the_entry_is_good_stores_it_as_normalised_and_gives_it_back()
    {
        var lee = await AddAsync("lee@example.com");

        var changed = await _book.UpdateAsync(Pat, lee.Id, lee.Version, new RecipientRequest(" Lee@Work.Example.com ", " Lee at work "), CancellationToken.None);

        Assert.Equal(new RecipientResponse(lee.Id, Pat, "lee@work.example.com", "Lee at work", lee.Version + 1), changed);
        Assert.Equal([changed], await _book.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_the_address_is_the_owners_own_is_refused_and_changes_nothing()
    {
        var lee = await AddAsync("lee@example.com");

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.UpdateAsync(Pat, lee.Id, lee.Version, new RecipientRequest("pat@example.com", "Me"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.OwnAddress, refusal.Code);
        Assert.Equal([lee], await _book.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_the_entry_is_not_valid_is_refused()
    {
        var lee = await AddAsync("lee@example.com");

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.UpdateAsync(Pat, lee.Id, lee.Version, new RecipientRequest("not an address", "Lee"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.AddressInvalid, refusal.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_the_recipient_is_not_the_users_is_refused_with_not_found()
    {
        var lee = await AddAsync("lee@example.com");

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.UpdateAsync(Kim, lee.Id, lee.Version, new RecipientRequest("lee@work.example.com", "Lee"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.NotFound, refusal.Code);
        Assert.Contains(lee.Id.ToString(), refusal.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_stale_is_refused_as_precondition_failed()
    {
        var lee = await AddAsync("lee@example.com");

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.UpdateAsync(Pat, lee.Id, lee.Version + 1, new RecipientRequest("lee@work.example.com", "Lee"), CancellationToken.None)
        );

        Assert.Same(PreconditionErrors.Failed, refusal.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_another_recipient_has_the_address_is_refused_as_taken()
    {
        var lee = await AddAsync("lee@example.com");
        await AddAsync("sam@example.com");

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _book.UpdateAsync(Pat, lee.Id, lee.Version, new RecipientRequest("Sam@Example.com", "Lee"), CancellationToken.None)
        );

        Assert.Same(RecipientErrors.AddressTaken, refusal.Code);
        Assert.Contains("sam@example.com", refusal.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task DeleteAsync_when_the_version_is_current_removes_the_recipient()
    {
        var lee = await AddAsync("lee@example.com");

        await _book.DeleteAsync(Pat, lee.Id, lee.Version, CancellationToken.None);

        Assert.Empty(await _book.ListAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task DeleteAsync_when_the_recipient_is_not_the_users_is_refused_with_not_found_and_when_stale_as_precondition_failed()
    {
        var lee = await AddAsync("lee@example.com");

        var notFound = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.DeleteAsync(Kim, lee.Id, lee.Version, CancellationToken.None));
        var stale = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.DeleteAsync(Pat, lee.Id, lee.Version + 1, CancellationToken.None));

        Assert.Same(RecipientErrors.NotFound, notFound.Code);
        Assert.Contains(lee.Id.ToString(), notFound.Message, StringComparison.Ordinal);
        Assert.Same(PreconditionErrors.Failed, stale.Code);
        Assert.Single(await _book.ListAsync(Pat, CancellationToken.None));
    }



    private async Task<RecipientResponse> AddAsync(string address)
    {
        return await _book.CreateAsync(Pat, new RecipientRequest(address, "Someone"), CancellationToken.None);
    }
}
