using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The scraper's two <c>result</c> calls (DESIGN §5; ADR 0012 §4): <c>POST /runs/{id}/requests/{r}/result</c>
/// reports a room lookup, and <c>POST /runs/{id}/flight-sets/{f}/result</c> a flight set. Each is safe to
/// repeat: the same body for the same attempt answers as the first one did.
/// </summary>
internal static class RunResultEndpoints
{
    /// <summary>The name of the room-lookup result in the OpenAPI document.</summary>
    internal const string ReportRoomsOperationId = "reportRooms";

    /// <summary>The name of the flight-set result in the OpenAPI document.</summary>
    internal const string ReportFlightsOperationId = "reportFlights";

    private const string Tag = "Runs";



    /// <summary>
    /// Maps the two <c>result</c> calls, each for callers who may execute runs.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapRunResults(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/runs/{id:guid}/requests/{requestId:guid}/result",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (Guid id, Guid requestId, RoomsResult result, RunResults results, CancellationToken cancellationToken) =>
                    ReportRoomsAsync(id, requestId, result, results, cancellationToken)
            )
            .WithName(ReportRoomsOperationId)
            .WithTags(Tag)
            .WithSummary("Reports what a claimed room lookup found; the same body again for the attempt changes nothing.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict,
                StatusCodes.Status422UnprocessableEntity
            )
            .RequirePermission(Permissions.ExecuteRuns);

        routes
            .MapPost
            (
                "/runs/{id:guid}/flight-sets/{flightSetId:guid}/result",
                (Guid id, Guid flightSetId, FlightsResult result, RunResults results, CancellationToken cancellationToken) =>
                    ReportFlightsAsync(id, flightSetId, result, results, cancellationToken)
            )
            .WithName(ReportFlightsOperationId)
            .WithTags(Tag)
            .WithSummary("Reports what a claimed flight set found; the same body again for the attempt changes nothing.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict,
                StatusCodes.Status422UnprocessableEntity
            )
            .RequirePermission(Permissions.ExecuteRuns);

        return routes;
    }



    /// <summary>
    /// Stores what a room lookup found and answers <c>204</c>.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="requestId">The request that was claimed.</param>
    /// <param name="result">The rooms, the error or what the site said, with the attempt token.</param>
    /// <param name="results">Takes the results.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: there is no body.
    /// <see cref="RunErrors.ResultInvalid"/>, <see cref="RunErrors.WorkNotFound"/>, <see cref="RunErrors.ResultConflict"/>
    /// or <see cref="RunErrors.AttemptSuperseded"/>: from <see cref="RunResults"/>.
    /// </exception>
    internal static async Task<NoContent> ReportRoomsAsync
    (
        Guid id,
        Guid requestId,
        RoomsResult? result,
        RunResults results,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(results);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await results
            .ReportRoomsAsync(id, requestId, result ?? throw new ErrorCodeException(GeneralErrors.Malformed), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.NoContent();
    }



    /// <summary>
    /// Stores what a flight-set lookup found and answers <c>204</c>.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="flightSetId">The flight set that was claimed.</param>
    /// <param name="result">The round trips, the error or what the site said, with the attempt token.</param>
    /// <param name="results">Takes the results.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: there is no body.
    /// <see cref="RunErrors.ResultInvalid"/>, <see cref="RunErrors.WorkNotFound"/>, <see cref="RunErrors.ResultConflict"/>
    /// or <see cref="RunErrors.AttemptSuperseded"/>: from <see cref="RunResults"/>.
    /// </exception>
    internal static async Task<NoContent> ReportFlightsAsync
    (
        Guid id,
        Guid flightSetId,
        FlightsResult? result,
        RunResults results,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(results);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await results
            .ReportFlightsAsync(id, flightSetId, result ?? throw new ErrorCodeException(GeneralErrors.Malformed), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.NoContent();
    }
}
