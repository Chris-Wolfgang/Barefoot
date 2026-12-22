using System.Net;
using Azure.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Api.Platform;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /system/database</c> says whether the database is online or paused without waking it
/// (Barefoot#130; ADR 0001 §5).
/// </summary>
public sealed class SystemDatabaseEndpointTests
{
    private static readonly string[] Production = ["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"];



    [Fact]
    public async Task MapSystemDatabase_when_the_api_is_built_maps_a_route_for_whoever_manages_the_settings()
    {
        await using var app = ApiHost.Create(Production);

        var endpoint = Endpoint(app);

        Assert.Equal(PermissionPolicies.NameOf(Permissions.ManageSettings), Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy);
        Assert.Equal(SystemDatabaseEndpoint.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["System"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.StartsWith("Says whether the database is online or paused", endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary, StringComparison.Ordinal);
    }



    [Fact]
    public async Task MapSystemDatabase_when_called_on_a_database_never_reached_answers_without_probing_it()
    {
        await using var app = ApiHost.Create(Production);
        var context = new DefaultHttpContext { RequestServices = app.Services };
        context.Response.Body = new MemoryStream();

        await Endpoint(app).RequestDelegate!(context);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(0, app.Services.GetRequiredService<DatabaseReadiness>().Attempts);
        context.Response.Body.Position = 0;
        using var body = new StreamReader(context.Response.Body);
        Assert.Equal("{\"status\":\"NotSet\"}", await body.ReadToEndAsync());
    }



    [Fact]
    public async Task AddDatabaseStatus_when_a_resource_id_names_no_database_stops_the_host_naming_the_key()
    {
        await using var app = ApiHost.Create([.. Production, "--DatabaseStatus:ResourceId=barefoot"]);

        var thrown = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IOptions<DatabaseStatusOptions>>().Value);

        Assert.Equal(ApiDatabaseStatus.NotADatabase, Assert.Single(thrown.Failures));
        Assert.StartsWith("DatabaseStatus:ResourceId ", ApiDatabaseStatus.NotADatabase, StringComparison.Ordinal);
    }



    [Fact]
    public async Task AddDatabaseStatus_when_built_signs_in_to_azure_as_the_default_credential_does()
    {
        await using var app = ApiHost.Create(Production);

        Assert.IsType<Azure.Identity.DefaultAzureCredential>(app.Services.GetRequiredService<TokenCredential>());
    }



    [Theory]
    [InlineData("Online", DatabaseStatus.Online)]
    [InlineData("Paused", DatabaseStatus.Paused)]
    public async Task GetAsync_when_azure_answers_reports_its_status(string named, DatabaseStatus expected)
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, $$$"""{"properties":{"status":"{{{named}}}"}}"""));
        using var http = handler.Client(DatabaseStatusReader.ManagementRoot);
        var reader = new DatabaseStatusReader
        (
            http,
            DelegatedTokenCredential.Create((_, _) => new AccessToken("arm-token", DateTimeOffset.MaxValue)),
            Microsoft.Extensions.Options.Options.Create(new DatabaseStatusOptions { ResourceId = "/subscriptions/0/resourceGroups/rg/providers/Microsoft.Sql/servers/s/databases/d" }),
            new RecordingLogger()
        );

        var answer = await SystemDatabaseEndpoint.GetAsync(reader, CancellationToken.None);

        Assert.Equal(new DatabaseStatusResponse(expected), answer.Value);
    }



    [Fact]
    public async Task GetAsync_when_no_reader_is_given_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => SystemDatabaseEndpoint.GetAsync(null!, CancellationToken.None));
    }



    private static RouteEndpoint Endpoint(IEndpointRouteBuilder app)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/system/database", StringComparison.Ordinal));
    }
}
