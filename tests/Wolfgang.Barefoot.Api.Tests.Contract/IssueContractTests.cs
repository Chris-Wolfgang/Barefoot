using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// Every issues operation, through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real host and a
/// database (ADR 0010 §5). The scraper raises issues, so a test writes them to the database.
/// </summary>
public sealed class IssueContractTests
{
    private static readonly Guid FirstId = new("0f4e2b1a-6c3d-4e5f-8a9b-1c2d3e4f5a6b");

    private static readonly Guid SecondId = new("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d");



    [Fact]
    public async Task ListAsync_when_nothing_was_raised_is_empty()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        Assert.Empty(await client.Issues.ListAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ListAsync_when_an_issue_is_open_gives_it_as_raised()
    {
        await using var host = await ContractHost.StartAsync();
        await RaiseAsync(host, FirstId);
        var client = host.Client();

        var issue = Assert.Single(await client.Issues.ListAsync(CancellationToken.None));

        Assert.Equal
        (
            new OpenIssueResponse(FirstId, IssueKind.WindowPassed, "Winter", "the window is moved", null, ContractHost.Today, null),
            issue
        );
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_open_stamps_it_with_the_time()
    {
        await using var host = await ContractHost.StartAsync();
        await RaiseAsync(host, FirstId);
        var client = host.Client();

        var acknowledged = await client.Issues.AcknowledgeAsync(FirstId, CancellationToken.None);

        Assert.Equal(ContractHost.Today, acknowledged.AcknowledgedUtc);
    }



    [Fact]
    public async Task AcknowledgeAllAsync_when_issues_are_open_stamps_each()
    {
        await using var host = await ContractHost.StartAsync();
        await RaiseAsync(host, FirstId);
        await RaiseAsync(host, SecondId);
        var client = host.Client();

        var acknowledged = await client.Issues.AcknowledgeAllAsync(CancellationToken.None);

        Assert.Equal(2, acknowledged.Count);
        Assert.All(acknowledged, issue => Assert.Equal(ContractHost.Today, issue.AcknowledgedUtc));
    }



    [Fact]
    public async Task AcknowledgeAsync_when_no_issue_has_the_id_throws_404()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Issues.AcknowledgeAsync(FirstId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, failure.Status);
    }



    private static Task RaiseAsync(ContractHost host, Guid id)
    {
        return host.ChangeDatabaseAsync
        (
            context => context.OpenIssues.Add
            (
                new OpenIssue
                {
                    Id = id,
                    UserId = AppUser.UnassignedOid,
                    Kind = IssueKind.WindowPassed,
                    Subject = "Winter",
                    ResolvesWhen = "the window is moved",
                    RaisedUtc = ContractHost.Today,
                }
            )
        );
    }
}
