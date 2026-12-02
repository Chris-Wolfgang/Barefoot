using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// Builds the API: its services, and every route under the version prefix (ADR 0010 §3).
/// </summary>
internal static class ApiHost
{
    /// <summary>The prefix every route lives under, for example <c>/api/v0</c>.</summary>
    internal const string RoutePrefix = "/api/" + ContractVersion.Name;



    /// <summary>
    /// Builds the API from a command line. The host is not started.
    /// </summary>
    /// <param name="args">The command line, without the name of the executable.</param>
    public static WebApplication Create(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // The records of the contract are written by the one context the client reads them with.
        builder
            .Services
            .ConfigureHttpJsonOptions
            (
                options => options
                    .SerializerOptions
                    .TypeInfoResolverChain
                    .Insert(0, ContractsJson.Default)
            );

        var app = builder.Build();

        app
            .MapGroup(RoutePrefix)
            .MapVersion();

        return app;
    }
}
