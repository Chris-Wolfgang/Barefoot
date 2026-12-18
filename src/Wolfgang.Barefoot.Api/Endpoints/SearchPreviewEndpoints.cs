using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>POST /searches/preview</c> answers what a definition would add to a run, and the dates its
/// window resolves to today, without saving anything (Barefoot#69, #66). The definition is checked as
/// creating it would check it: a broken rule is a <c>422</c> with its typed code.
/// </summary>
internal static class SearchPreviewEndpoints
{
    /// <summary>The name of the operation in the OpenAPI document.</summary>
    internal const string OperationId = "previewSearch";



    /// <summary>
    /// Maps <c>POST /searches/preview</c>.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapSearchPreview(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/searches/preview",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (SearchDefinition definition, ISearchPreviewService previews, CancellationToken cancellationToken) =>
                    PreviewAsync(definition, previews, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags(SearchWriteEndpoints.Tag)
            .WithSummary("Says what a search would add to a run, and the dates its window resolves to, without saving it.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status422UnprocessableEntity
            )
            .RequirePermission(Permissions.EditOwnSearches);

        return routes;
    }



    /// <summary>
    /// Answers <c>200</c> with what <paramref name="definition"/> would add to a run.
    /// </summary>
    /// <param name="definition">The definition as the editor has it.</param>
    /// <param name="previews">Works out the preview.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">What <see cref="ISearchPreviewService.PreviewAsync"/> refuses.</exception>
    internal static async Task<Ok<SearchPreviewResponse>> PreviewAsync
    (
        SearchDefinition definition,
        ISearchPreviewService previews,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var preview = await previews
            .PreviewAsync(definition, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(preview);
    }
}
