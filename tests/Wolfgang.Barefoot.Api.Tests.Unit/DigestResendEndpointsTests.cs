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
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /digests/{id}/resend</c> mails a stored digest again, for its owner or an Admin
/// (Barefoot#108; DESIGN §9).
/// </summary>
public sealed class DigestResendEndpointsTests
{
    private const string Route = "/digests/{id:guid}/resend";

    private static readonly Guid Owner = Guid.Parse("77000000-0000-4000-8000-000000000001");

    private static readonly Guid Stranger = Guid.Parse("77000000-0000-4000-8000-000000000002");

    private static readonly Guid RunId = Guid.Parse("77000000-0000-4000-8000-000000000003");

    private static readonly DateTimeOffset Now = new(2027, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private static readonly PendingDelivery Digest = new()
    {
        Id = Guid.Parse("77000000-0000-4000-8000-000000000004"),
        SearchId = Guid.Parse("77000000-0000-4000-8000-000000000005"),
        Address = "owner@example.com",
        Subject = "Jamaica in March",
        HtmlBody = "<p>Three rooms</p>",
        TextBody = "Three rooms",
    };

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly DigestResend _resend;



    public DigestResendEndpointsTests()
    {
        var searches = new InMemoryRunNoticeStore();

        searches.Hold(Digest.SearchId, new SearchOwner(Owner, "Jamaica in March"));
        _store.Hold(RunId, Digest, Owner, Now.AddDays(-1));
        _resend = new DigestResend(_store, _client, TestClock.At(Now), new DeliveryIssues(searches, new InMemoryIssueStore()));
    }



    [Fact]
    public async Task MapDigestResends_when_the_api_is_built_maps_a_POST_for_those_who_read_their_own()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app);

        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.ReadOwn),
            Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy
        );
        Assert.Equal(DigestResendEndpoints.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Digests"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(["POST"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal
        (
            "Mails the stored digest again, unchanged, and says where its delivery stands.",
            endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary
        );
    }



    [Fact]
    public async Task MapDigestResends_when_the_api_is_built_lists_each_problem_status_of_the_route()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var problems = RouteOf(app)
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
            .Select(produces => produces.StatusCode)
            .Order();

        Assert.Equal([401, 403, 404, 503], problems);
    }



    [Fact]
    public async Task ResendAsync_when_the_caller_owns_the_search_mails_it_again_and_answers_the_delivery()
    {
        var caller = new TestCaller { PersonId = Owner, Roles = [AppRoles.Editor] };

        var result = await DigestResendEndpoints.ResendAsync(Digest.Id, _resend, caller, CancellationToken.None);

        Assert.Equal(Digest.Id, result.Value!.Id);
        Assert.Equal(DeliveryStatus.Sent, result.Value.Status);
        Assert.Equal("owner@example.com", Assert.Single(_client.Sent).ToAddress);
    }



    [Fact]
    public async Task ResendAsync_when_the_caller_is_an_Admin_mails_another_users_digest()
    {
        var caller = new TestCaller { PersonId = Stranger, Roles = [AppRoles.Admin] };

        var result = await DigestResendEndpoints.ResendAsync(Digest.Id, _resend, caller, CancellationToken.None);

        Assert.Equal(Digest.Id, result.Value!.Id);
        Assert.Single(_client.Sent);
    }



    [Fact]
    public async Task ResendAsync_when_the_digest_is_another_users_is_refused_with_not_found_and_mails_nothing()
    {
        var caller = new TestCaller { PersonId = Stranger, Roles = [AppRoles.Editor] };

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => DigestResendEndpoints.ResendAsync(Digest.Id, _resend, caller, CancellationToken.None)
        );

        Assert.Same(DigestErrors.NotFound, refusal.Code);
        Assert.Empty(_client.Sent);
    }



    [Fact]
    public async Task ResendAsync_when_given_no_resend_or_caller_throws()
    {
        var caller = new TestCaller { PersonId = Owner, Roles = [AppRoles.Editor] };

        await Assert.ThrowsAsync<ArgumentNullException>("resend", () => DigestResendEndpoints.ResendAsync(Digest.Id, null!, caller, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("caller", () => DigestResendEndpoints.ResendAsync(Digest.Id, _resend, null!, CancellationToken.None));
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
