using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// Every recipients operation, through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real host
/// and a database (ADR 0010 §5). The book is the Unassigned user's, who is the caller.
/// </summary>
public sealed class RecipientContractTests
{
    private static readonly Guid Owner = AppUser.UnassignedOid;



    [Fact]
    public async Task CreateAsync_when_the_address_is_new_adds_it_to_both_lists()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var created = await client.Recipients.CreateAsync(Owner, new RecipientRequest("pat@example.test", "Pat"), CancellationToken.None);

        Assert.Equal(("pat@example.test", "Pat", Owner), (created.Address, created.DisplayName, created.OwnerId));
        Assert.Equal(created, Assert.Single(await client.Recipients.ListAsync(Owner, CancellationToken.None)));
        Assert.Equal(created, Assert.Single(await client.Recipients.ListOwnAsync(CancellationToken.None)));
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_current_changes_the_recipient()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Recipients.CreateAsync(Owner, new RecipientRequest("pat@example.test", "Pat"), CancellationToken.None);

        var updated = await client.Recipients.UpdateAsync(Owner, created.Id, created.Version, new RecipientRequest("pat@example.test", "Pat Example"), CancellationToken.None);

        Assert.Equal("Pat Example", updated.DisplayName);
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_stale_throws_412_precondition_failed()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Recipients.CreateAsync(Owner, new RecipientRequest("pat@example.test", "Pat"), CancellationToken.None);

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Recipients.UpdateAsync(Owner, created.Id, created.Version + 1, new RecipientRequest("pat@example.test", "Pat"), CancellationToken.None));

        Assert.Equal((HttpStatusCode.PreconditionFailed, PreconditionErrors.Failed.Name), (failure.Status, failure.Problem?.Code));
    }



    [Fact]
    public async Task DeleteAsync_when_the_version_is_current_removes_the_recipient()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Recipients.CreateAsync(Owner, new RecipientRequest("pat@example.test", "Pat"), CancellationToken.None);

        await client.Recipients.DeleteAsync(Owner, created.Id, created.Version, CancellationToken.None);

        Assert.Empty(await client.Recipients.ListOwnAsync(CancellationToken.None));
    }
}
