using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>DELETE /settings/{key}</c> puts a setting back to its default, for an Admin, if it is still at
/// the version <c>If-Match</c> names (Barefoot#123; ADR 0011 §5).
/// </summary>
public sealed class SettingResetEndpointsTests : IDisposable
{
    private const string Lease = "run.lease_seconds";

    private readonly InMemorySettingStore _store = new();

    private readonly SettingCache _cache = new();

    private readonly SettingService _service;

    private readonly DefaultHttpContext _httpContext = new();



    public SettingResetEndpointsTests()
    {
        _service = new SettingService(BarefootSettings.Registry, _store, _cache, new TestCaller { PersonId = Guid.NewGuid() }, TestClock.Create());
    }



    public void Dispose()
    {
        _cache.Dispose();
    }



    [Fact]
    public async Task MapSettings_when_the_api_is_built_maps_the_DELETE_for_ManageSettings_only_with_its_answers()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/settings/{key}", StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.SequenceEqual(["DELETE"])
            );

        Assert.Equal(SettingsEndpoints.ResetOperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Settings"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ManageSettings)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.Equal
        (
            [204, 401, 403, 404, 412, 428, 503],
            endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>().Select(produces => produces.StatusCode).Order()
        );
        Assert.All
        (
            endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>().Where(produces => produces.StatusCode != 204),
            produces => Assert.Equal(typeof(ProblemResponse), produces.Type)
        );
    }



    [Fact]
    public async Task ResetAsync_when_If_Match_names_the_current_version_removes_the_stored_value_and_answers_204()
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);
        _httpContext.Request.Headers.IfMatch = "\"1\"";

        var result = await ResetAsync(Lease);

        Assert.IsType<NoContent>(result);
        Assert.Empty(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("*")]
    public async Task ResetAsync_when_If_Match_is_missing_or_any_throws_precondition_required_and_keeps_the_value(string? ifMatch)
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);

        if (ifMatch is not null)
        {
            _httpContext.Request.Headers.IfMatch = ifMatch;
        }

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => ResetAsync(Lease));

        Assert.Same(PreconditionErrors.Required, thrown.Code);
        Assert.Single(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Theory]
    [InlineData("\"2\"")]
    [InlineData("1")]
    public async Task ResetAsync_when_If_Match_is_not_the_current_version_throws_precondition_failed_and_keeps_the_value(string ifMatch)
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);
        _httpContext.Request.Headers.IfMatch = ifMatch;

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => ResetAsync(Lease));

        Assert.Same(PreconditionErrors.Failed, thrown.Code);
        Assert.Single(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ResetAsync_when_no_setting_has_the_name_throws_not_found()
    {
        _httpContext.Request.Headers.IfMatch = "\"0\"";

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => ResetAsync("run.no_such_key"));

        Assert.Same(SettingErrors.NotFound, thrown.Code);
    }



    private Task<NoContent> ResetAsync(string key)
    {
        return SettingsEndpoints.ResetAsync(key, _service, _httpContext.Request, CancellationToken.None);
    }
}
