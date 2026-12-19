using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// How a worker completes a search for a run (DESIGN §5, §9; ADR 0006):
/// <c>POST /runs/{id}/searches/{searchId}/complete</c> builds the search's digest and stores it,
/// waiting to be sent, stores the totals of the search's part of the run, and answers how the run
/// went for the search. Nothing is sent.
/// </summary>
internal static class SearchCompletionEndpoints
{
    /// <summary>The name of the operation in the OpenAPI document.</summary>
    internal const string OperationId = "completeSearch";

    private const string Tag = "Runs";



    /// <summary>
    /// Maps <c>POST /runs/{id}/searches/{searchId}/complete</c> for callers who may execute runs.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapSearchCompletion(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/runs/{id:guid}/searches/{searchId:guid}/complete",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (Guid id, Guid searchId, SearchCompletion completion, SearchRunTotals totals, CancellationToken cancellationToken) =>
                    CompleteAsync(id, searchId, completion, totals, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags(Tag)
            .WithSummary("Stores the search's digest for the run, to be sent later, and says how the run went for the search.")
            .ProducesProblems
            (
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict
            )
            .RequirePermission(Permissions.ExecuteRuns);

        return routes;
    }



    /// <summary>
    /// Completes the search for the run and answers its outcome. A repeat stores no second digest.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="searchId">The search whose work is done.</param>
    /// <param name="completion">Completes searches.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.SearchNotFound"/> or <see cref="RunErrors.SearchNotSettled"/>: from
    /// <see cref="SearchCompletion"/>.
    /// </exception>
    internal static async Task<Ok<SearchRunResponse>> CompleteAsync
    (
        Guid id,
        Guid searchId,
        SearchCompletion completion,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(completion);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var outcome = await completion
            .CompleteAsync(id, searchId, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(outcome);
    }



    /// <summary>
    /// Completes the search for the run, then stores the totals of the search's part of the run for
    /// the searches list and the Dashboard (Barefoot#828), and answers its outcome. A repeat stores
    /// no second digest; it stores the totals again, as they are then.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="searchId">The search whose work is done.</param>
    /// <param name="completion">Completes searches.</param>
    /// <param name="totals">Stores the totals.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.SearchNotFound"/> or <see cref="RunErrors.SearchNotSettled"/>: from
    /// <see cref="SearchCompletion"/>. No totals are stored then.
    /// </exception>
    internal static async Task<Ok<SearchRunResponse>> CompleteAsync
    (
        Guid id,
        Guid searchId,
        SearchCompletion completion,
        SearchRunTotals totals,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(totals);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var answer = await CompleteAsync(id, searchId, completion, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await totals
            .StoreAsync(id, searchId, cancellationToken)
            .ConfigureAwait(false);

        return answer;
    }
}
