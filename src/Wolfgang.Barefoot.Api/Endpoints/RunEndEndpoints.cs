using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// How a worker ends a run (DESIGN §5; ADR 0003): <c>POST /runs/{id}/finish</c> when its work is done,
/// which derives Complete, Incomplete or Failed, and <c>POST /runs/{id}/abort</c> when it stopped early,
/// with a reason; the rest of an aborted run waits for a resume.
/// </summary>
internal static class RunEndEndpoints
{
    /// <summary>The name of the finish operation in the OpenAPI document.</summary>
    internal const string FinishOperationId = "finishRun";

    /// <summary>The name of the abort operation in the OpenAPI document.</summary>
    internal const string AbortOperationId = "abortRun";

    private const string Tag = "Runs";



    /// <summary>
    /// Maps <c>POST /runs/{id}/finish</c> and <c>POST /runs/{id}/abort</c>, each for callers who may
    /// execute runs.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapRunEnds(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/runs/{id:guid}/finish",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (Guid id, RunEnding ending, CancellationToken cancellationToken) =>
                    FinishAsync(id, ending, cancellationToken)
            )
            .WithName(FinishOperationId)
            .WithTags(Tag)
            .WithSummary("Ends the run and says how it ended: Complete, Incomplete or Failed.")
            .ProducesProblems
            (
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict
            )
            .RequirePermission(Permissions.ExecuteRuns);

        routes
            .MapPost
            (
                "/runs/{id:guid}/abort",
                (Guid id, AbortRunRequest request, RunEnding ending, CancellationToken cancellationToken) =>
                    AbortAsync(id, request, ending, cancellationToken)
            )
            .WithName(AbortOperationId)
            .WithTags(Tag)
            .WithSummary("Ends the run early, with the worker's reason; what is left waits for a resume.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict
            )
            .RequirePermission(Permissions.ExecuteRuns);

        return routes;
    }



    /// <summary>
    /// Ends the run and answers it, with the status its work earned.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="ending">Ends runs.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NotFound"/> or <see cref="RunErrors.NotInProgress"/>: from <see cref="RunEnding"/>.
    /// </exception>
    internal static async Task<Ok<RunResponse>> FinishAsync
    (
        Guid id,
        RunEnding ending,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(ending);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var run = await ending
            .FinishAsync(id, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(run);
    }



    /// <summary>
    /// Ends the run early with the worker's reason and answers <c>204</c>.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="request">Why the worker stopped.</param>
    /// <param name="ending">Ends runs.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: no reason is given.
    /// <see cref="RunErrors.NotFound"/> or <see cref="RunErrors.NotInProgress"/>: from <see cref="RunEnding"/>.
    /// </exception>
    internal static async Task<NoContent> AbortAsync
    (
        Guid id,
        AbortRunRequest? request,
        RunEnding ending,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(ending);

        if (string.IsNullOrWhiteSpace(request?.Reason))
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await ending
            .AbortAsync(id, request, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.NoContent();
    }
}
