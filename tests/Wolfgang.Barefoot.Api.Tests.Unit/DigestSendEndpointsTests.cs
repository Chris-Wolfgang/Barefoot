using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /runs/{id}/digests/send</c> mails a run's waiting digests, for a caller who may send
/// digests (Barefoot#106; DESIGN §5, §9).
/// </summary>
public sealed class DigestSendEndpointsTests
{
    private const string Route = "/runs/{id:guid}/digests/send";

    private static readonly Guid RunId = Guid.Parse("76000000-0000-4000-8000-000000000001");

    private static readonly Guid SearchId = Guid.Parse("76000000-0000-4000-8000-000000000002");

    private static readonly Guid Owner = Guid.Parse("76000000-0000-4000-8000-000000000003");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly DigestSending _sending;



    public DigestSendEndpointsTests()
    {
        var runs = new InMemoryRunStore();
        var searches = new InMemoryRunNoticeStore();

        runs.Hold(new RunState(RunId, RunStatus.Complete, Now));
        searches.Hold(SearchId, new SearchOwner(Owner, "Winter week"));
        _sending = new DigestSending
        (
            _store,
            _client,
            TestClock.At(Now),
            runs,
            new RunEnding(runs, new InMemorySettings(), TestClock.At(Now)),
            new DeliveryIssues(searches, new InMemoryIssueStore())
        );
    }



    [Fact]
    public async Task MapDigestSends_when_the_api_is_built_maps_a_POST_that_needs_SendDigests()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app);

        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.SendDigests),
            Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy
        );
        Assert.Equal(DigestSendEndpoints.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Runs"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(["POST"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal
        (
            "Mails every digest of the run that waits to be sent and says how many were sent and how many failed.",
            endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary
        );
    }



    [Fact]
    public async Task MapDigestSends_when_the_api_is_built_lists_each_problem_status_of_the_route()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var problems = RouteOf(app)
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
            .Select(produces => produces.StatusCode)
            .Order();

        Assert.Equal([401, 403, 503], problems);
    }



    [Fact]
    public async Task SendAsync_when_digests_wait_mails_one_message_each_and_answers_the_counts()
    {
        _store.Hold(RunId, Delivery(Guid.Parse("76000000-0000-4000-8000-000000000011"), "lee@example.com"));
        _store.Hold(RunId, Delivery(Guid.Parse("76000000-0000-4000-8000-000000000012"), "sam@example.com"));
        _client.Refuse("sam@example.com", "The mailbox is full.");

        var result = await DigestSendEndpoints.SendAsync(RunId, _sending, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(SentCount: 1, FailedCount: 1), result.Value);
        Assert.Equal("lee@example.com", Assert.Single(_client.Sent).ToAddress);
    }



    [Fact]
    public async Task SendAsync_when_called_again_sends_nothing_more()
    {
        _store.Hold(RunId, Delivery(Guid.Parse("76000000-0000-4000-8000-000000000011"), "lee@example.com"));
        await DigestSendEndpoints.SendAsync(RunId, _sending, CancellationToken.None);

        var again = await DigestSendEndpoints.SendAsync(RunId, _sending, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(SentCount: 0, FailedCount: 0), again.Value);
        Assert.Single(_client.Sent);
    }



    [Fact]
    public async Task SendAsync_when_given_no_sending_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "sending",
            () => DigestSendEndpoints.SendAsync(RunId, null!, CancellationToken.None)
        );
    }



    private static PendingDelivery Delivery(Guid id, string address)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = SearchId,
            Address = address,
            Subject = "Winter week",
            HtmlBody = $"<p>{address}</p>",
            TextBody = $"To {address}",
        };
    }



    private static RouteEndpoint RouteOf(IEndpointRouteBuilder app)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + Route, StringComparison.Ordinal));
    }
}
