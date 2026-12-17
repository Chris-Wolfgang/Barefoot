using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRecipientStoreSurvivorTests
{
    private static readonly Guid Pat = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Kim = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private readonly InMemoryRecipientStore _store = new();



    [Fact]
    public async Task CountAsync_when_owners_hold_different_numbers_counts_only_their_own()
    {
        await _store.AddAsync(new NewRecipient(Pat, "lee@example.com", "Lee Example"), CancellationToken.None);
        await _store.AddAsync(new NewRecipient(Pat, "sam@example.com", "Sam Example"), CancellationToken.None);
        await _store.AddAsync(new NewRecipient(Kim, "ann@example.com", "Ann Example"), CancellationToken.None);

        Assert.Equal((2, 1), (await _store.CountAsync(Pat, CancellationToken.None), await _store.CountAsync(Kim, CancellationToken.None)));
    }
}
