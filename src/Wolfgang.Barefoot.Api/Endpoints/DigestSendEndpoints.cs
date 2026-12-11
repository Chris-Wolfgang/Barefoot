using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>POST /runs/{id}/digests/send</c>, the last step of the job (DESIGN §5, §9; ADR 0006 §1): mails
/// every digest of the run that waits to be sent and answers how many were sent and how many failed.
/// A repeat finds nothing waiting and sends nothing more.
/// </summary>
internal static class DigestSendEndpoints
{
    /// <summary>The name of the operation in the OpenAPI document.</summary>
    internal const string OperationId = "sendDigests";

    private const string Tag = "Runs";



    /// <summary>
    /// Maps <c>POST /runs/{id}/digests/send</c> for callers who may send digests.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapDigestSends(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/runs/{id:guid}/digests/send",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (Guid id, DigestSending sending, CancellationToken cancellationToken) =>
                    SendAsync(id, sending, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags(Tag)
            .WithSummary("Mails every digest of the run that waits to be sent and says how many were sent and how many failed.")
            .ProducesProblems
            (
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden
            )
            .RequirePermission(Permissions.SendDigests);

        return routes;
    }



    /// <summary>
    /// Mails the run's waiting digests and answers the counts.
    /// </summary>
    /// <param name="id">The run.</param>
    /// <param name="sending">Mails stored digests.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Ok<DigestSendResponse>> SendAsync
    (
        Guid id,
        DigestSending sending,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(sending);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var counts = await sending
            .SendPendingAsync(id, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(counts);
    }
}
