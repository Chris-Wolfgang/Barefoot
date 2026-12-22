using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Platform;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /system/database</c>: whether the database is online or paused, for the Admin (Barefoot#130;
/// ADR 0001 §5). It answers from Azure, not from the database, so it sits before the readiness gate and
/// asking never wakes a paused database.
/// </summary>
internal static class SystemDatabaseEndpoint
{
    /// <summary>The name of the operation in the OpenAPI document, which the client binds to.</summary>
    internal const string OperationId = "getDatabaseStatus";



    /// <summary>
    /// Maps <c>GET /system/database</c> for callers who manage the settings.
    /// </summary>
    /// <param name="routes">The routes under the version prefix, before the readiness gate.</param>
    public static RouteHandlerBuilder MapSystemDatabase(this IEndpointRouteBuilder routes)
    {
        return routes
            .MapGet
            (
                "/system/database",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (DatabaseStatusReader reader, CancellationToken cancellationToken) =>
                    GetAsync(reader, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags("System")
            .WithSummary("Says whether the database is online or paused, as Azure reports it. Asking does not wake the database.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ManageSettings);
    }



    /// <summary>
    /// Whether the database is online or paused, as <paramref name="reader"/> reads it from Azure.
    /// </summary>
    /// <param name="reader">Asks Azure.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Ok<DatabaseStatusResponse>> GetAsync(DatabaseStatusReader reader, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reader);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var status = await reader
            .ReadAsync(cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(new DatabaseStatusResponse(status));
    }
}
