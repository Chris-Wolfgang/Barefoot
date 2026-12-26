using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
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
/// <c>POST /issues/{id}/resolve</c>: an Admin resolves by hand an Open issue that nothing resolves on
/// its own (ADR 0008 §7; Barefoot#1028).
/// </summary>
public sealed class IssueResolveEndpointTests
{
    private static readonly Guid Ada = Guid.Parse("76100000-0000-4000-8000-000000000001");

    private static readonly Guid Bea = Guid.Parse("76100000-0000-4000-8000-000000000002");

    private static readonly Guid Run = Guid.Parse("76100000-0000-4000-8000-0000000000a1");

    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();

    private readonly TestCaller _caller = new() { PersonId = Ada, Roles = [AppRoles.Admin] };

    private readonly IssueService _issues;



    public IssueResolveEndpointTests()
    {
        _issues = new IssueService(_store, _caller, TestClock.At(Now));
        _store.HoldAdmins(Ada, Bea);
    }



    [Fact]
    public async Task MapIssues_when_the_api_is_built_maps_the_resolve_route_for_ResolveIssues_with_its_summary_and_problems()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/issues/{id:guid}/resolve", StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.SequenceEqual(["POST"])
            );

        Assert.Equal(IssueEndpoints.ResolveOperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal("resolveIssue", IssueEndpoints.ResolveOperationId);
        Assert.Equal([IssueEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            "Resolves by hand, for every Admin, one of the caller's issues that nothing resolves on its own, and lists the caller's issues as they then stand.",
            endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary
        );
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ResolveIssues)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.Equal
        (
            [400, 401, 403, 404, 409, 422, 503],
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task ResolveAsync_when_an_Admin_resolves_a_negative_fare_issue_answers_the_issues_left()
    {
        await _store.RaiseForAdminsAsync(NegativeFareIssue.Of(Run, "LS", 900m, 1000m, 1, Now), CancellationToken.None);
        var issue = (await _issues.ListAsync(CancellationToken.None))[0];

        var result = await IssueEndpoints.ResolveAsync(issue.Id, new ResolveIssueRequest("Checked."), _issues, CancellationToken.None);

        Assert.Empty(result.Value!);
        Assert.Empty(_store.OpenForAdmins);
    }



    [Fact]
    public async Task ResolveAsync_when_the_caller_is_an_Editor_is_refused_as_forbidden()
    {
        await _store.RaiseForAdminsAsync(NegativeFareIssue.Of(Run, "LS", 900m, 1000m, 1, Now), CancellationToken.None);
        var issue = (await _issues.ListAsync(CancellationToken.None))[0];
        _caller.Roles = [AppRoles.Editor];

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => IssueEndpoints.ResolveAsync(issue.Id, new ResolveIssueRequest(null), _issues, CancellationToken.None));

        Assert.Same(GeneralErrors.Forbidden, refusal.Code);
        Assert.Equal(2, _store.OpenForAdmins.Count);
    }



    [Fact]
    public async Task ResolveAsync_when_given_no_service_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("issues", () => IssueEndpoints.ResolveAsync(Guid.Empty, new ResolveIssueRequest(null), null!, CancellationToken.None));
    }
}
