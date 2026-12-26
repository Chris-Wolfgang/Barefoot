using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// <c>resolveIssue</c> through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real
/// host and a database (ADR 0010 §5; Barefoot#1028). The local sign-in is an Admin.
/// </summary>
public sealed class IssueResolveContractTests
{
    private static readonly Guid IssueId = new("2b3c4d5e-6f7a-4b8c-9d0e-1f2a3b4c5d6e");

    private static readonly Guid RunId = new("3c4d5e6f-7a8b-4c9d-8e1f-2a3b4c5d6e7f");



    [Fact]
    public async Task ResolveAsync_when_the_issue_is_an_airfare_below_zero_resolves_it_and_lists_what_is_left()
    {
        await using var host = await ContractHost.StartAsync();
        await RaiseAsync(host, IssueKind.NegativeFareStored);
        var client = host.Client();

        var open = await client.Issues.ResolveAsync(IssueId, new ResolveIssueRequest("Checked the run."), CancellationToken.None);

        Assert.Empty(open);
        Assert.Empty(await client.Issues.ListAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ResolveAsync_when_the_issue_resolves_itself_throws_409()
    {
        await using var host = await ContractHost.StartAsync();
        await RaiseAsync(host, IssueKind.WindowPassed);
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Issues.ResolveAsync(IssueId, new ResolveIssueRequest(null), CancellationToken.None));

        Assert.Equal(HttpStatusCode.Conflict, failure.Status);
        Assert.Single(await client.Issues.ListAsync(CancellationToken.None));
    }



    private static Task RaiseAsync(ContractHost host, IssueKind kind)
    {
        return host.ChangeDatabaseAsync
        (
            context => context.OpenIssues.Add
            (
                new OpenIssue
                {
                    Id = IssueId,
                    UserId = AppUser.UnassignedOid,
                    Kind = kind,
                    Subject = "A run stored 1 airfare(s) below zero.",
                    ResolvesWhen = "Nothing clears it on its own.",
                    TargetId = RunId,
                    RaisedUtc = ContractHost.Today,
                }
            )
        );
    }
}
