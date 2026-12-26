using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// How a worker begins (DESIGN §5; ADR 0019): <c>POST /runs</c> starts a run over every active search,
/// and <c>POST /runs/resume</c> puts the last unfinished run back in progress. Each answers with the run
/// and the values the worker must use for it.
/// </summary>
internal static class RunStartEndpoints
{
    /// <summary>The name of the start operation in the OpenAPI document.</summary>
    internal const string StartOperationId = "startRun";

    /// <summary>The name of the resume operation in the OpenAPI document.</summary>
    internal const string ResumeOperationId = "resumeRun";

    private const string Tag = "Runs";



    /// <summary>
    /// Maps <c>POST /runs</c> and <c>POST /runs/resume</c>, each for callers who may execute runs.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapRunStarts(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/runs",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (StartRunRequest request, RunStarter starter, CancellationToken cancellationToken) =>
                    StartAsync(request, starter, cancellationToken)
            )
            .WithName(StartOperationId)
            .WithTags(Tag)
            .WithSummary("Starts a run over every active search, with its whole work list; 409 while a worker holds a lease or claimed work within one lease length.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status409Conflict
            )
            .RequirePermission(Permissions.ExecuteRuns);

        routes
            .MapPost
            (
                "/runs/resume",
                (RunStarter starter, CancellationToken cancellationToken) =>
                    ResumeAsync(starter, cancellationToken)
            )
            .WithName(ResumeOperationId)
            .WithTags(Tag)
            .WithSummary("Puts the last unfinished run back in progress; 404 when there is none, 409 while a worker holds a lease or claimed work within one lease length.")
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
    /// Starts a run and answers <c>201</c>, pointing at <c>GET /runs/current</c>, the run in flight.
    /// </summary>
    /// <param name="request">What started the run.</param>
    /// <param name="starter">Starts runs.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: the request does not say what started the run.
    /// <see cref="RunErrors.InProgress"/>: from <see cref="RunStarter"/>.
    /// </exception>
    internal static async Task<Created<RunResponse>> StartAsync
    (
        StartRunRequest? request,
        RunStarter starter,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(starter);

        if (string.IsNullOrWhiteSpace(request?.Trigger))
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var run = await starter
            .StartAsync(request, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Created(ApiHost.RoutePrefix + "/runs/current", run);
    }



    /// <summary>
    /// Puts the last unfinished run back in progress and answers it, or refuses with <c>404</c> when
    /// there is nothing to resume.
    /// </summary>
    /// <param name="starter">Starts and resumes runs.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NothingToResume"/>: the last run succeeded, or there is no run.
    /// <see cref="RunErrors.InProgress"/>: from <see cref="RunStarter"/>.
    /// </exception>
    internal static async Task<Ok<RunResponse>> ResumeAsync
    (
        RunStarter starter,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(starter);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var run = await starter
            .ResumeAsync(cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(run ?? throw new ErrorCodeException(RunErrors.NothingToResume));
    }
}
