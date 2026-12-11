using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /system/running</c>: which builds are running, for the "What is running" panel of the
/// Admin's Settings page (DESIGN §12; Barefoot#115). It puts this API's build and contract, the
/// schema the readiness probe last read, and the worker that last claimed work side by side.
/// </summary>
internal static class SystemRunningEndpoint
{
    /// <summary>The name of the operation in the OpenAPI document.</summary>
    internal const string OperationId = "getRunning";



    /// <summary>
    /// Maps <c>GET /system/running</c> for callers who manage the settings.
    /// </summary>
    /// <param name="routes">The routes under the version prefix, behind the readiness gate.</param>
    public static IEndpointRouteBuilder MapSystemRunning(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet
            (
                "/system/running",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (DatabaseReadiness readiness, IRunMonitorStore runs, CancellationToken cancellationToken) =>
                    GetAsync(readiness, runs, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags("System")
            .WithSummary("Says which builds are running: this API's, the database schema's and the last worker's.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ManageSettings);

        return routes;
    }



    /// <summary>
    /// This API's build and contract, the schema the readiness probe last read, and the worker that
    /// last claimed work.
    /// </summary>
    internal static async Task<Ok<RunningResponse>> GetAsync
    (
        DatabaseReadiness readiness,
        IRunMonitorStore runs,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(readiness);
        ArgumentNullException.ThrowIfNull(runs);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var worker = await runs
            .ReadLastWorkerAsync(cancellationToken)
            .ConfigureAwait(false);

        var api = VersionEndpoint.Current;
        var schema = readiness.Schema;

        return TypedResults.Ok
        (
            new RunningResponse
            (
                api.BuildVersion,
                api.ContractVersion,
                api.Revision,
                schema?.Current,
                schema?.UpToDate ?? false,
                worker?.Name,
                worker?.BuildVersion,
                worker?.LastSeenUtc
            )
        );
    }
}
