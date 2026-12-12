using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The caller's Open issues (ADR 0008 §7; Barefoot#114): <c>GET /issues</c> lists them,
/// <c>POST /issues/{id}/acknowledge</c> and <c>POST /issues/acknowledge</c> stop their pop-up. The
/// work is done by <see cref="IIssueService"/>.
/// </summary>
internal static class IssueEndpoints
{
    internal const string ListOperationId = "listIssues";

    internal const string AcknowledgeOperationId = "acknowledgeIssue";

    internal const string AcknowledgeAllOperationId = "acknowledgeAllIssues";

    internal const string Tag = "Issues";



    /// <summary>
    /// Maps the routes of the Open issues, for any signed-in person.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapIssues(this IEndpointRouteBuilder routes)
    {
        // Lambdas, not method groups: the OpenAPI document would take its words from the methods'
        // XML comments, which are written for this code's readers.
        routes
            .MapGet
            (
                "/issues",
                (IIssueService issues, CancellationToken cancellationToken) => ListAsync(issues, cancellationToken)
            )
            .WithName(ListOperationId)
            .WithTags(Tag)
            .WithSummary("Lists the caller's issues that are not resolved, the newest first.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapPost
            (
                "/issues/{id:guid}/acknowledge",
                (Guid id, IIssueService issues, CancellationToken cancellationToken) => AcknowledgeAsync(id, issues, cancellationToken)
            )
            .WithName(AcknowledgeOperationId)
            .WithTags(Tag)
            .WithSummary("Stops one of the caller's issues showing in the pop-up; it stays listed until it is resolved.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapPost
            (
                "/issues/acknowledge",
                (IIssueService issues, CancellationToken cancellationToken) => AcknowledgeAllAsync(issues, cancellationToken)
            )
            .WithName(AcknowledgeAllOperationId)
            .WithTags(Tag)
            .WithSummary("Stops every one of the caller's issues showing in the pop-up and lists them as they then stand.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        return routes;
    }



    /// <summary>The caller's unresolved issues, the newest first.</summary>
    internal static async Task<Ok<IReadOnlyList<OpenIssueResponse>>> ListAsync(IIssueService issues, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issues);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var open = await issues
            .ListAsync(cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(open);
    }



    /// <summary>Acknowledges one of the caller's issues and answers it as it then stands.</summary>
    internal static async Task<Ok<OpenIssueResponse>> AcknowledgeAsync(Guid id, IIssueService issues, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issues);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var acknowledged = await issues
            .AcknowledgeAsync(id, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(acknowledged);
    }



    /// <summary>Acknowledges every one of the caller's issues and answers them as they then stand.</summary>
    internal static async Task<Ok<IReadOnlyList<OpenIssueResponse>>> AcknowledgeAllAsync(IIssueService issues, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issues);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var open = await issues
            .AcknowledgeAllAsync(cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(open);
    }
}
