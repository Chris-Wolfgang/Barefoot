using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.SystemStatus;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /system/dashboard</c>: the Admin's landing page, with the last run, the budget and what
/// needs attention (DESIGN §12; Barefoot#115).
/// </summary>
internal static class SystemDashboardEndpoint
{
    /// <summary>The name of the operation in the OpenAPI document.</summary>
    internal const string OperationId = "getSystemDashboard";



    /// <summary>
    /// Maps <c>GET /system/dashboard</c> for callers who manage the settings.
    /// </summary>
    /// <param name="routes">The routes under the version prefix, behind the readiness gate.</param>
    public static IEndpointRouteBuilder MapSystemDashboard(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet
            (
                "/system/dashboard",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (SystemDashboard dashboard, CancellationToken cancellationToken) =>
                    GetAsync(dashboard, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags("System")
            .WithSummary("Answers the System dashboard: the last run, the budget, this month's digests and what needs attention.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ManageSettings);

        return routes;
    }



    /// <summary>
    /// The System dashboard.
    /// </summary>
    /// <param name="dashboard">Puts the dashboard together.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Ok<SystemDashboardResponse>> GetAsync(SystemDashboard dashboard, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dashboard);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var answer = await dashboard
            .GetAsync(cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(answer);
    }
}
