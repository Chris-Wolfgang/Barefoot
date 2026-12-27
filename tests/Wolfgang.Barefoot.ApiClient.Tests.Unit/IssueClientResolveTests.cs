using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="IssueClient.ResolveAsync"/>: an Admin's resolve by hand is <c>POST /issues/{id}/resolve</c>
/// with the note, signed in and with no version (Barefoot#1028).
/// </summary>
public sealed class IssueClientResolveTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("30000000-0000-4000-8000-000000000103");

    private static readonly OpenIssueResponse Other = new(Guid.Parse("30000000-0000-4000-8000-000000000104"), IssueKind.NegativeFareStored, "A run stored 1 airfare(s) below zero.", "Nothing clears it on its own.", TargetId: null, TestClock.DefaultStart, AcknowledgedUtc: null);



    [Fact]
    public async Task ResolveAsync_when_given_an_issue_and_a_note_posts_the_note_to_its_route_and_reads_the_issues_left()
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, "[" + JsonSerializer.Serialize(Other, ContractsJson.Default.OpenIssueResponse) + "]"));
        using var http = handler.Client(Root);

        var open = await Client(http).ResolveAsync(Id, new ResolveIssueRequest("Checked the run."), CancellationToken.None);

        Assert.Equal(Other, Assert.Single(open));
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/issues/{Id}/resolve"), "Bearer token", IfMatch: null, """{"note":"Checked the run."}"""),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ResolveAsync_when_given_no_request_throws_before_sending()
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, "[]"));
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<ArgumentNullException>("request", () => Client(http).ResolveAsync(Id, null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Issues.IIssueService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Issues;
    }
}
