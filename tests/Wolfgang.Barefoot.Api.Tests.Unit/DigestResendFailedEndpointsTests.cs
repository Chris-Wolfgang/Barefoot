using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary><c>POST /digests/resend-failed</c>: retry all failed (DESIGN §12, Deliveries; Barefoot#119).</summary>
public sealed class DigestResendFailedEndpointsTests
{
    private static readonly Guid Search = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid ToLee = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2026, 11, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly DigestResend _resend;



    public DigestResendFailedEndpointsTests()
    {
        var searches = new InMemoryRunNoticeStore();
        searches.Hold(Search, new SearchOwner(Owner, "Winter week"));
        _resend = new DigestResend(_store, _client, TestClock.At(Now), new DeliveryIssues(searches, new InMemoryIssueStore()));
        _store.Hold
        (
            Guid.Parse("60000000-0000-4000-8000-000000000001"),
            new PendingDelivery
            {
                Id = ToLee,
                SearchId = Search,
                Address = "lee@example.com",
                Subject = "Winter week",
                HtmlBody = "<p>From $4,800.</p>",
                TextBody = "From $4,800.",
            },
            Owner,
            Now.AddDays(-1)
        );
    }



    [Fact]
    public async Task MapDigestResends_when_the_api_is_built_maps_a_POST_to_resend_the_failed_for_whoever_manages_any_user()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/digests/resend-failed", StringComparison.Ordinal));

        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.ManageAnyUser),
            Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy
        );
        Assert.Equal(DigestResendEndpoints.FailedOperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Digests"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(["POST"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal
        (
            "Mails every failed digest again, oldest first, and counts how many went out.",
            endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary
        );
        Assert.Equal
        (
            [401, 403, 503],
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task ResendFailedAsync_when_a_digest_failed_mails_it_again_and_answers_the_counts()
    {
        await _store.RecordFailedAsync(ToLee, "The mailbox is full.", CancellationToken.None);

        var answer = await DigestResendEndpoints.ResendFailedAsync(_resend, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(1, 0), answer.Value);
        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(ToLee));
    }



    [Fact]
    public async Task ResendFailedAsync_when_given_no_resend_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("resend", () => DigestResendEndpoints.ResendFailedAsync(null!, CancellationToken.None));
    }
}
