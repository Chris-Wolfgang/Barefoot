using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The digest operations, through the real <see cref="ApiClient.ApiClient"/> to the real host and a
/// database (ADR 0010 §5). A digest is made when a search of a run is complete.
/// </summary>
public sealed class DigestContractTests
{
    [Fact]
    public async Task ListAsync_when_a_search_completed_gives_its_digest_for_the_owner_as_pending()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var (run, search) = await CompletedSearchAsync(client);

        var page = await client.Digests.ListAsync(new DigestFilter(RunId: run), new PageRequest(), CancellationToken.None);

        var digest = Assert.Single(page.Items);
        Assert.Equal((search, "owner@example.test", DeliveryStatus.Pending), (digest.SearchId, digest.RecipientAddress, digest.Status));
    }



    [Fact]
    public async Task ListMineAsync_when_the_caller_owns_the_search_gives_the_same_digest()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var (run, _) = await CompletedSearchAsync(client);
        var listed = Assert.Single((await client.Digests.ListAsync(new DigestFilter(RunId: run), new PageRequest(), CancellationToken.None)).Items);

        var mine = await client.Digests.ListMineAsync(new DigestFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal(listed, Assert.Single(mine.Items));
    }



    [Fact]
    public async Task GetContentAsync_when_the_digest_exists_gives_its_subject_and_bodies()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var (run, _) = await CompletedSearchAsync(client);
        var listed = Assert.Single((await client.Digests.ListAsync(new DigestFilter(RunId: run), new PageRequest(), CancellationToken.None)).Items);

        var content = await client.Digests.GetContentAsync(listed.Id, CancellationToken.None);

        Assert.Equal((listed.Id, listed.Subject), (content.Id, content.Subject));
        Assert.NotEmpty(content.TextBody);
    }



    [Fact]
    public async Task SendPendingAsync_when_a_digest_waits_sends_it_once()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var (run, _) = await CompletedSearchAsync(client);

        var first = await client.Digests.SendPendingAsync(run, CancellationToken.None);
        var second = await client.Digests.SendPendingAsync(run, CancellationToken.None);

        Assert.Equal((1, 0), (first.SentCount, first.FailedCount));
        Assert.Equal((0, 0), (second.SentCount, second.FailedCount));
    }



    [Fact]
    public async Task ResendAsync_when_the_digest_was_sent_sends_it_again()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var (run, _) = await CompletedSearchAsync(client);
        await client.Digests.SendPendingAsync(run, CancellationToken.None);
        var sent = Assert.Single((await client.Digests.ListAsync(new DigestFilter(RunId: run), new PageRequest(), CancellationToken.None)).Items);

        var resent = await client.Digests.ResendAsync(sent.Id, CancellationToken.None);

        Assert.Equal(DeliveryStatus.Sent, resent.Status);
        Assert.True(resent.AttemptCount > sent.AttemptCount);
    }



    [Fact]
    public async Task ResendFailedAsync_when_nothing_failed_sends_nothing()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var resent = await client.Digests.ResendFailedAsync(CancellationToken.None);

        Assert.Equal((0, 0), (resent.SentCount, resent.FailedCount));
    }



    private static async Task<(Guid Run, Guid Search)> CompletedSearchAsync(ApiClient.ApiClient client)
    {
        var created = await client.Searches.CreateAsync(SearchContractTests.Winter, ownerId: null, CancellationToken.None);
        var active = await client.Searches.ActivateAsync(created.Id, created.Version, CancellationToken.None);
        var run = await client.Runs.StartAsync(new StartRunRequest("scheduled"), CancellationToken.None);

        while (await client.Runs.ClaimLookupAsync(run.Id, new ClaimRequest("worker-1"), CancellationToken.None) is { } lookup)
        {
            await client.Runs.ReportRoomsAsync(run.Id, lookup.RequestId, new RoomsResult(lookup.Attempt, [], null), CancellationToken.None);
        }

        await client.Runs.CompleteSearchAsync(run.Id, active.Id, CancellationToken.None);

        return (run.Id, active.Id);
    }
}
