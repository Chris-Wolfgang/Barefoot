using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The scraper's two <c>claim</c> calls (DESIGN §5; ADR 0003): <c>POST /runs/{id}/requests/claim</c>
/// leases the next room lookup of a run, and <c>POST /runs/{id}/flight-sets/claim</c> the next flight set.
/// The API sets every lease from <c>run.lease_seconds</c>; the worker names itself and nothing else.
/// </summary>
internal static class RunClaimEndpoints
{
    /// <summary>The name of the room-lookup claim in the OpenAPI document.</summary>
    internal const string ClaimLookupOperationId = "claimLookup";

    /// <summary>The name of the flight-set claim in the OpenAPI document.</summary>
    internal const string ClaimFlightSetOperationId = "claimFlightSet";

    private const string Tag = "Runs";



    /// <summary>
    /// Maps the two <c>claim</c> calls, each for callers who may execute runs.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapRunClaims(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/runs/{id:guid}/requests/claim",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (Guid id, ClaimRequest request, RunClaims claims, CancellationToken cancellationToken) =>
                    ClaimLookupAsync(id, request, claims, cancellationToken)
            )
            .WithName(ClaimLookupOperationId)
            .WithTags(Tag)
            .WithSummary("Leases the next room lookup of the run, in run order; 204 when none is left.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict
            )
            .RequirePermission(Permissions.ExecuteRuns);

        routes
            .MapPost
            (
                "/runs/{id:guid}/flight-sets/claim",
                (Guid id, ClaimRequest request, RunClaims claims, CancellationToken cancellationToken) =>
                    ClaimFlightSetAsync(id, request, claims, cancellationToken)
            )
            .WithName(ClaimFlightSetOperationId)
            .WithTags(Tag)
            .WithSummary("Leases the next flight set of the run; 204 when none is left.")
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
    /// Leases the next room lookup of the run, or answers <c>204</c> when none is left to claim.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="request">Who claims.</param>
    /// <param name="claims">Hands out the work.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: the request does not name the worker.
    /// <see cref="RunErrors.NotFound"/> or <see cref="RunErrors.NotInProgress"/>: from <see cref="RunClaims"/>.
    /// </exception>
    internal static async Task<Results<Ok<ClaimedLookup>, NoContent>> ClaimLookupAsync
    (
        Guid id,
        ClaimRequest request,
        RunClaims claims,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(claims);

        var claimed = await claims
            .ClaimLookupAsync(id, Named(request), cancellationToken)
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            .ConfigureAwait(false);

        return claimed is null
            ? TypedResults.NoContent()
            : TypedResults.Ok(claimed);
    }



    /// <summary>
    /// Leases the next flight set of the run, or answers <c>204</c> when none is left to claim.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="request">Who claims.</param>
    /// <param name="claims">Hands out the work.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: the request does not name the worker.
    /// <see cref="RunErrors.NotFound"/> or <see cref="RunErrors.NotInProgress"/>: from <see cref="RunClaims"/>.
    /// </exception>
    internal static async Task<Results<Ok<ClaimedFlightSet>, NoContent>> ClaimFlightSetAsync
    (
        Guid id,
        ClaimRequest request,
        RunClaims claims,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(claims);

        var claimed = await claims
            .ClaimFlightSetAsync(id, Named(request), cancellationToken)
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            .ConfigureAwait(false);

        return claimed is null
            ? TypedResults.NoContent()
            : TypedResults.Ok(claimed);
    }



    /// <summary>
    /// The request, once it is known to name the worker. A claim without one could not be read, so it
    /// is answered as malformed rather than reaching <see cref="RunClaims"/>, which throws on it.
    /// </summary>
    /// <exception cref="ErrorCodeException"><see cref="GeneralErrors.Malformed"/>: no worker is named.</exception>
    private static ClaimRequest Named(ClaimRequest? request)
    {
        return string.IsNullOrWhiteSpace(request?.Worker)
            ? throw new ErrorCodeException(GeneralErrors.Malformed)
            : request;
    }
}
