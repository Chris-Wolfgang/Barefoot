using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts.PriceHistory;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.PriceHistory;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The Price history screen (DESIGN §12; Barefoot#100, #101, #102):
/// <c>GET /searches/{searchId}/price-history/options</c> answers what its room and check-in pickers
/// offer for one resort, and <c>GET /searches/{searchId}/price-history</c> the captures of one room
/// on one check-in date, which the chart and its table are both drawn from.
/// </summary>
internal static class PriceHistoryEndpoints
{
    internal const string OptionsOperationId = "getPriceHistoryOptions";

    internal const string GetOperationId = "getPriceHistory";

    internal const string Tag = "Price history";



    /// <summary>
    /// Maps the two reads, for any caller who may read their own data.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapPriceHistory(this IEndpointRouteBuilder routes)
    {
        // Lambdas, not method groups: the OpenAPI document would take its words from the methods'
        // XML comments, which are written for this code's readers.
        routes
            .MapGet
            (
                "/searches/{searchId:guid}/price-history/options",
                (Guid searchId, [FromQuery(Name = "resortId")] Guid resortId, IPriceHistoryService history, CancellationToken cancellationToken)
                    => GetOptionsAsync(searchId, resortId, history, cancellationToken)
            )
            .WithName(OptionsOperationId)
            .WithTags(Tag)
            .WithSummary("Lists the rooms and check-in dates one search captured at one of its resorts.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound
            )
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet
            (
                "/searches/{searchId:guid}/price-history",
                (Guid searchId, [AsParameters] PriceHistoryParameters parameters, IPriceHistoryService history, CancellationToken cancellationToken)
                    => GetAsync(searchId, parameters, history, cancellationToken)
            )
            .WithName(GetOperationId)
            .WithTags(Tag)
            .WithSummary("Reads every capture of one room on one check-in date, oldest first, with the change since the one before.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound
            )
            .RequirePermission(Permissions.ReadOwn);

        return routes;
    }



    /// <summary>What the pickers offer.</summary>
    internal static async Task<Ok<PriceHistoryOptionsResponse>> GetOptionsAsync
    (
        Guid searchId,
        Guid resortId,
        IPriceHistoryService history,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(history);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var options = await history
            .GetOptionsAsync(searchId, resortId, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(options);
    }



    /// <summary>The captures of one room on one check-in date.</summary>
    internal static async Task<Ok<PriceHistoryResponse>> GetAsync
    (
        Guid searchId,
        PriceHistoryParameters parameters,
        IPriceHistoryService history,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(history);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var read = await history
            .GetAsync(parameters.QueryFor(searchId), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(read);
    }
}
