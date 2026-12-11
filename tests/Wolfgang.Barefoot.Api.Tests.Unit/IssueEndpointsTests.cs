using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /issues</c>, <c>POST /issues/{id}/acknowledge</c> and <c>POST /issues/acknowledge</c>: the
/// caller's Open issues, for any signed-in person (ADR 0008 §7; Barefoot#114).
/// </summary>
public sealed class IssueEndpointsTests
{
    private static readonly Guid Pat = Guid.Parse("76000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();

    private readonly IssueService _issues;



    public IssueEndpointsTests()
    {
        _issues = new IssueService(_store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Viewer] }, new FakeTimeProvider(Now));
    }



    [Theory]
    [InlineData("GET", "/issues", IssueEndpoints.ListOperationId, "Lists the caller's issues that are not resolved, the newest first.", new[] { 401, 403, 503 })]
    [InlineData("POST", "/issues/{id:guid}/acknowledge", IssueEndpoints.AcknowledgeOperationId, "Stops one of the caller's issues showing in the pop-up; it stays listed until it is resolved.", new[] { 401, 403, 404, 503 })]
    [InlineData("POST", "/issues/acknowledge", IssueEndpoints.AcknowledgeAllOperationId, "Stops every one of the caller's issues showing in the pop-up and lists them as they then stand.", new[] { 401, 403, 503 })]
    public async Task MapIssues_when_the_api_is_built_maps_the_route_for_ReadOwn_with_its_summary_and_problems
    (
        string method,
        string route,
        string operationId,
        string summary,
        int[] statuses
    )
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.SequenceEqual([method])
            );

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([IssueEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(summary, endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ReadOwn)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.Equal
        (
            statuses,
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task ListAsync_when_called_answers_the_callers_open_issues()
    {
        await RaiseAsync(IssueKind.DeliveryFailed);

        var result = await IssueEndpoints.ListAsync(_issues, CancellationToken.None);

        Assert.Equal(IssueKind.DeliveryFailed, Assert.Single(result.Value!).Kind);
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_the_callers_answers_it_acknowledged_now()
    {
        await RaiseAsync(IssueKind.DeliveryFailed);
        var issue = (await _issues.ListAsync(CancellationToken.None))[0];

        var result = await IssueEndpoints.AcknowledgeAsync(issue.Id, _issues, CancellationToken.None);

        Assert.Equal(issue with { AcknowledgedUtc = Now }, result.Value);
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_not_the_callers_is_refused_with_not_found()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => IssueEndpoints.AcknowledgeAsync(Guid.Empty, _issues, CancellationToken.None));

        Assert.Same(IssueErrors.NotFound, refusal.Code);
    }



    [Fact]
    public async Task AcknowledgeAllAsync_when_called_answers_every_issue_acknowledged_now()
    {
        await RaiseAsync(IssueKind.DeliveryFailed);
        await RaiseAsync(IssueKind.WindowPassed);

        var result = await IssueEndpoints.AcknowledgeAllAsync(_issues, CancellationToken.None);

        Assert.Equal([Now, Now], result.Value!.Select(issue => issue.AcknowledgedUtc));
    }



    [Fact]
    public async Task ListAsync_when_given_no_service_throws_and_so_do_the_acknowledgements()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("issues", () => IssueEndpoints.ListAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("issues", () => IssueEndpoints.AcknowledgeAsync(Guid.Empty, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("issues", () => IssueEndpoints.AcknowledgeAllAsync(null!, CancellationToken.None));
    }



    private Task<bool> RaiseAsync(IssueKind kind)
    {
        return _store.RaiseAsync
        (
            new NewIssue
            {
                UserId = Pat,
                Kind = kind,
                Subject = kind + " happened.",
                ResolvesWhen = "It is put right.",
                RaisedUtc = Now.AddHours(-1),
            },
            CancellationToken.None
        );
    }
}
