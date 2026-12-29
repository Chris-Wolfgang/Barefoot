using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /system/schema</c>: the schema the database is at against the one this build expects
/// (Barefoot#126). It answers while the database is not ready (ADR 0017 §10), from the schema the
/// readiness probe read through <see cref="SchemaProbe"/>, the code path <c>bf-maint</c> uses.
/// </summary>
internal static class SystemSchemaEndpoint
{
    /// <summary>The name of the operation in the OpenAPI document, which the client binds to.</summary>
    internal const string OperationId = "getSystemSchema";



    /// <summary>
    /// Maps <c>GET /system/schema</c>.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static RouteHandlerBuilder MapSystemSchema(this IEndpointRouteBuilder routes)
    {
        return routes
            .MapGet("/system/schema", Get)
            .WithName(OperationId)
            .WithTags("System")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ManageSettings);
    }



    /// <summary>
    /// The schema the database is at against the one this build expects, as the last probe that reached
    /// the database read it; while none has, the <c>503</c> of the readiness state.
    /// </summary>
    /// <remarks>
    /// A call is a request in ADR 0001's sense: it starts a probe when the state calls for one, and it
    /// never opens a connection of its own.
    /// </remarks>
    /// <param name="readiness">The readiness of the host.</param>
    internal static Results<Ok<SchemaResponse>, ReadinessProblem> Get(DatabaseReadiness readiness)
    {
        // A probe that answers between the check and the refusal leaves no refusal, and a schema to report.
        return readiness.Check() is not (ReadinessState.Ready or ReadinessState.MissingMigration or ReadinessState.NewerSchema)
            && ReadinessProblem.Of(readiness) is { } problem
            ? problem
            : TypedResults.Ok(SchemaReport.Of(readiness.Schema!));
    }
}
