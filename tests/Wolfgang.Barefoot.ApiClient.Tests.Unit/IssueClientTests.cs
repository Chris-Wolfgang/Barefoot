using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="IssueClient"/>: each <see cref="Core.Issues.IIssueService"/> call becomes the operation
/// it is bound to, signed in.
/// </summary>
public sealed class IssueClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("30000000-0000-4000-8000-000000000003");

    private static readonly OpenIssueResponse Issue = new(Id, IssueKind.ResortOffline, "Beaches Negril", "it answers again", TargetId: null, TestClock.DefaultStart, AcknowledgedUtc: null);

    private static readonly string Answer = JsonSerializer.Serialize(Issue, ContractsJson.Default.OpenIssueResponse);



    [Fact]
    public async Task ListAsync_when_called_reads_the_open_issues()
    {
        using var handler = Answering("[" + Answer + "]");
        using var http = handler.Client(Root);

        var issues = await Client(http).ListAsync(CancellationToken.None);

        Assert.Equal(Issue, Assert.Single(issues));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/issues"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task AcknowledgeAsync_when_given_an_issue_posts_to_its_route_without_a_version()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        var acknowledged = await Client(http).AcknowledgeAsync(Id, CancellationToken.None);

        Assert.Equal(Issue, acknowledged);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/issues/{Id}/acknowledge"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task AcknowledgeAllAsync_when_called_posts_once_and_reads_every_issue()
    {
        using var handler = Answering("[" + Answer + "]");
        using var http = handler.Client(Root);

        var acknowledged = await Client(http).AcknowledgeAllAsync(CancellationToken.None);

        Assert.Equal(Issue, Assert.Single(acknowledged));
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/issues/acknowledge"), "Bearer token"), Assert.Single(handler.Requests));
    }



    private static Core.Issues.IIssueService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Issues;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
