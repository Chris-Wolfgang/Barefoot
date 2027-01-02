using System.Reflection;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /version</c>: the build that answered and the contract it serves (ADR 0010 §8). Every client
/// asks it before its first real call.
/// </summary>
internal static class VersionEndpoint
{
    /// <summary>The name of the operation in the OpenAPI document, which the client binds to.</summary>
    internal const string OperationId = "getVersion";



    /// <summary>
    /// What this build answers. It is the same for every call, and reading it touches no database.
    /// </summary>
    internal static readonly VersionResponse Current = new
    (
        BuildVersionOf(typeof(VersionEndpoint).Assembly),
        ContractVersion.Name,
        ContractVersion.Revision
    );



    /// <summary>
    /// Maps <c>GET /version</c>, the operation of the contract. It is mapped at the root, outside the
    /// version prefix (ADR 0017 §10), so a client of any contract version can ask it.
    /// </summary>
    /// <param name="routes">The routes at the root.</param>
    public static RouteHandlerBuilder MapVersion(this IEndpointRouteBuilder routes)
    {
        return MapAnonymous(routes)
            .WithName(OperationId);
    }



    /// <summary>
    /// Maps the copy of <c>GET /version</c> under the version prefix, for the clients built before the
    /// operation moved to the root (Barefoot#913). It is not in the OpenAPI document, and it goes with
    /// <c>v0</c>.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static RouteHandlerBuilder MapVersionCopy(this IEndpointRouteBuilder routes)
    {
        return MapAnonymous(routes)
            .ExcludeFromDescription();
    }



    private static RouteHandlerBuilder MapAnonymous(IEndpointRouteBuilder routes)
    {
        return routes
            .MapGet("/version", () => TypedResults.Ok(Current))
            .WithTags("Version")
            // Anonymous: a client asks which contract the API serves before it sends anything else, and
            // the answer holds nothing a caller may not know.
            .AllowAnonymous();
    }



    /// <summary>
    /// The version an assembly was built as, for a person to read; the assembly's own version when the
    /// build recorded no other.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    internal static string BuildVersionOf(Assembly assembly)
    {
        return assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            ?? assembly.GetName().Version!.ToString();
    }
}
