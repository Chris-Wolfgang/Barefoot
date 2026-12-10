using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Api.Tests.Unit.Readiness;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class SystemSchemaEndpointTests
{
    [Fact]
    public async Task MapSystemSchema_when_the_api_is_built_maps_a_route_for_whoever_manages_the_settings()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/system/schema", StringComparison.Ordinal));

        Assert.Equal(PermissionPolicies.NameOf(Permissions.ManageSettings), Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy);
        Assert.Equal(SystemSchemaEndpoint.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["System"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>(), produces => produces.StatusCode == 503);
    }



    [Theory]
    [MemberData(nameof(Answered))]
    public async Task Get_when_the_probe_answered_reports_the_schema_it_read(SchemaStatus schema, SchemaResponse expected)
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(schema));

        var answer = SystemSchemaEndpoint.Get(readiness);

        Assert.Equal(expected, Assert.IsType<Ok<SchemaResponse>>(answer.Result).Value);
    }



    public static TheoryData<SchemaStatus, SchemaResponse> Answered => new()
    {
        { Readinesses.Current, new SchemaResponse("002_b", "002_b", true) },
        { Readinesses.Behind, new SchemaResponse("001_a", "003_c", false) },
        { Readinesses.Ahead, new SchemaResponse("009_z", "001_a", false) },
    };



    [Fact]
    public void Get_when_never_asked_starts_the_probe_and_answers_waking()
    {
        using var gate = new SemaphoreSlim(0);
        var readiness = Readinesses.New(Held(gate), TestClock.Create());

        var answer = SystemSchemaEndpoint.Get(readiness);
        gate.Release();

        Assert.Equal(DatabaseErrors.Waking, Assert.IsType<ReadinessProblem>(answer.Result).Code);
        Assert.Equal(1, readiness.Attempts);
    }



    [Fact]
    public async Task Get_when_the_database_cannot_be_reached_answers_unavailable()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("no route to host")));

        var answer = SystemSchemaEndpoint.Get(readiness);

        Assert.Equal(ReadinessState.Unavailable, readiness.State);
        Assert.Equal(DatabaseErrors.Unavailable, Assert.IsType<ReadinessProblem>(answer.Result).Code);
    }



    private static Func<CancellationToken, Task<SchemaStatus>> Held(SemaphoreSlim gate)
    {
        return async token =>
        {
            await gate.WaitAsync(token);

            return Readinesses.Current;
        };
    }
}
