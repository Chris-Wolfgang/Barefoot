using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Configuration;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Api.Readiness;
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
                options =>
                {
                    options
                        .SerializerOptions
                        .TypeInfoResolverChain
                        .Insert(0, ContractsJson.Default);

                    // A number is a number: the contract does not take "7" where it says 7.
                    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;

                    // The context's own options are not carried into these: a member that is null where
                    // the record does not allow it, or a constructor parameter that is missing, makes the
                    // body unreadable (400 request.malformed) rather than reaching code that trusts it.
                    options.SerializerOptions.RespectNullableAnnotations = true;
                    options.SerializerOptions.RespectRequiredConstructorParameters = true;
                }
            );

        builder
            .Services
            .AddExceptionHandler<ProblemExceptionHandler>();

        LogTraceIds(builder.Logging);
        QuietDatabaseCommands(builder.Logging);

        builder
            .Services
            .AddOpenApi(ContractVersion.Name, ContractDocument.Configure);

        // Auth:Mode decides who a request is signed in as; a wrong value stops the API here.
        builder.AddSignIn();

        // The database and the services; a missing or wrong connection is refused at start, by key.
        builder.AddBarefoot();

        var app = builder.Build();

        // A key no option reads is reported, so a setting typed in the wrong place cannot hide.
        UnknownConfigurationKeys.Warn(app.Configuration, app.Logger);

        UseMiddleware(app);

        MapRoutes(app);

        return app;
    }



    /// <summary>
    /// Puts the middleware in order: response compression, problem details for failures and
    /// bare statuses, CORS, and sign-in.
    /// </summary>
    /// <param name="app">The application.</param>
    private static void UseMiddleware(WebApplication app)
    {
        // First, so that a problem detail is compressed as any other answer is. An authentication
        // endpoint is never compressed, not even its problem details (ADR 0012 §6, BREACH).
        app.UseResponseCompression();

        // Next in the pipeline, so that a failure anywhere after it is answered as a problem detail.
        // ProblemExceptionHandler answers every exception, so the pipeline the middleware asks for as
        // its fallback has nothing in it.
        app.UseExceptionHandler(_ => { });

        // An answer that would leave with a status and no body gets the problem detail of that status.
        app.UseStatusCodePages(BareStatusProblems.WriteAsync);

        // Before sign-in, so a browser's preflight is answered without a token (Barefoot#140).
        app.UseCors();

        // After the status-code pages, so a challenge (401) or a refusal (403) is answered as a problem.
        app.UseAuthentication();
        app.UseAuthorization();
    }



    /// <summary>
    /// Maps every route: at the root, <c>GET /version</c> and <c>GET /readiness</c>; under the version
    /// prefix, the ones answerable whatever the state of the database, and the data endpoints behind
    /// <see cref="ReadinessGate"/>; and the OpenAPI document.
    /// </summary>
    /// <param name="app">The application.</param>
    private static void MapRoutes(WebApplication app)
    {
        // Outside the version prefix, so a client of any contract version can ask them (ADR 0017 §10).
        app.MapVersion();
        app.MapReadiness();

        // Answerable whatever the state of the database (ADR 0001 §2). The copies of /version and
        // /readiness serve the clients built before they moved to the root, and go with v0 (Barefoot#913).
        var open = app.MapGroup(RoutePrefix);
        open.MapVersionCopy();
        open.MapReadinessCopy();
        open.MapSystemSchema();

        // Every data endpoint maps on this group: until the database is ready it answers the readiness 503.
        var api = ReadinessGate.MapGated(open);

        // After the readiness gate, so a token is checked against the user row only once the database is
        // ready (ADR 0005: a token older than the caller's sessions is 401).
        api.AddEndpointFilter<SessionGate>();

        api.MapRecipients();
        api.MapIssues();
        api.MapDigests();
        api.MapSearches();
        api.MapReferenceData();
        api.MapSearchLifecycle();
        api.MapSearchWrites();
        api.MapSearchPreview();
        api.MapSearchesForOwners();
        api.MapSettings();
        api.MapUsers();
        api.MapRuns();
        api.MapSystemRunning();
        api.MapSystemDashboard();
        api.MapRunStarts();
        api.MapRunClaims();
        api.MapRunResults();
        api.MapSearchCompletion();
        api.MapDigestSends();
        api.MapDigestResends();
        api.MapCatalogSnapshots();
        api.MapRunEnds();
        api.MapResults();
        api.MapDashboard();
        api.MapPriceHistory();
        api.MapDigestLists();

        // Anonymous: the contract is public, and it is committed in this repository.
        app
            .MapOpenApi()
            .AllowAnonymous();
    }



    /// <summary>
    /// Makes every log entry of a call carry the trace id its problem detail reports (Barefoot#142):
    /// the trace id is kept in each entry's scopes, and the console writes the scopes.
    /// </summary>
    /// <param name="logging">The host's logging.</param>
    internal static void LogTraceIds(ILoggingBuilder logging)
    {
        logging
            .Configure(options => options.ActivityTrackingOptions |= ActivityTrackingOptions.TraceId)
            .AddSimpleConsole(options => options.IncludeScopes = true);
    }



    /// <summary>
    /// Logs EF Core's database commands from Warning up only (DESIGN §14; Barefoot#142). At
    /// Information each command would write its SQL into the log of every call.
    /// </summary>
    /// <param name="logging">The host's logging.</param>
    internal static void QuietDatabaseCommands(ILoggingBuilder logging) =>
        logging.AddFilter(DbLoggerCategory.Database.Command.Name, LogLevel.Warning);
}
