using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>/settings</c> as an Admin reads and changes it (ADR 0011 §2 and §5), over the real registry and
/// a store in memory.
/// </summary>
public sealed class SettingsEndpointsTests : IDisposable
{
    private const string Lease = "run.lease_seconds";

    private readonly InMemorySettingStore _store = new();

    private readonly SettingCache _cache = new();

    private readonly SettingService _service;

    private readonly DefaultHttpContext _httpContext = new();



    public SettingsEndpointsTests()
    {
        _service = new SettingService(BarefootSettings.Registry, _store, _cache, new TestCaller { PersonId = Guid.NewGuid() }, TestClock.Create());
    }



    public void Dispose()
    {
        _cache.Dispose();
    }



    [Theory]
    [InlineData("GET", "/settings", SettingsEndpoints.ListOperationId)]
    [InlineData("GET", "/settings/{key}", SettingsEndpoints.GetOperationId)]
    [InlineData("PUT", "/settings/{key}", SettingsEndpoints.SetOperationId)]
    public async Task MapSettings_when_the_api_is_built_maps_the_route_for_ManageSettings_only(string method, string route, string operationId)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.SequenceEqual([method])
            );

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Settings"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ManageSettings)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
    }



    [Fact]
    public async Task ListAsync_when_called_gives_every_setting_and_may_be_kept_only_privately()
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);

        var result = await SettingsEndpoints.ListAsync(_service, _httpContext.Response, CancellationToken.None);

        Assert.Equal(BarefootSettings.Registry.All.Count, result.Value!.Count);
        Assert.Equal("120", result.Value.Single(setting => string.Equals(setting.Key, Lease, StringComparison.Ordinal)).Value);
        Assert.Equal(SettingsEndpoints.PrivateNoCache, _httpContext.Response.Headers.CacheControl.ToString());
    }



    [Fact]
    public async Task GetAsync_when_the_setting_is_stored_gives_it_with_its_version_as_the_etag()
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);
        _store.Set(Lease, "90", TestClock.DefaultStart);

        var result = await GetAsync(ifNoneMatch: null);

        var ok = Assert.IsType<Ok<SettingResponse>>(result.Result);
        Assert.Equal("90", ok.Value!.Value);
        Assert.Equal("\"2\"", _httpContext.Response.Headers.ETag.ToString());
        Assert.Equal(SettingsEndpoints.PrivateNoCache, _httpContext.Response.Headers.CacheControl.ToString());
    }



    [Fact]
    public async Task GetAsync_when_nothing_is_stored_gives_the_default_with_etag_0()
    {
        var result = await GetAsync(ifNoneMatch: null);

        var ok = Assert.IsType<Ok<SettingResponse>>(result.Result);
        Assert.Equal("300", ok.Value!.Value);
        Assert.Equal("\"0\"", _httpContext.Response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task GetAsync_when_If_None_Match_names_the_current_version_answers_304()
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);

        var result = await GetAsync("\"1\"");

        var status = Assert.IsType<StatusCodeHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status304NotModified, status.StatusCode);
        Assert.Equal("\"1\"", _httpContext.Response.Headers.ETag.ToString());
    }



    [Theory]
    [InlineData("W/\"1\"")]
    [InlineData("*")]
    public async Task GetAsync_when_If_None_Match_is_the_weak_tag_or_any_answers_304(string ifNoneMatch)
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);

        var result = await GetAsync(ifNoneMatch);

        var status = Assert.IsType<StatusCodeHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status304NotModified, status.StatusCode);
    }



    [Theory]
    [InlineData("\"0\"")]
    public async Task GetAsync_when_If_None_Match_names_another_version_gives_the_setting(string ifNoneMatch)
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);

        var result = await GetAsync(ifNoneMatch);

        Assert.IsType<Ok<SettingResponse>>(result.Result);
    }



    [Fact]
    public async Task GetAsync_when_no_setting_has_the_name_throws_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SettingsEndpoints.GetAsync("run.unknown", _service, _httpContext.Request, _httpContext.Response, CancellationToken.None)
        );

        Assert.Same(SettingErrors.NotFound, thrown.Code);
    }



    [Fact]
    public async Task SetAsync_when_If_Match_names_the_current_version_stores_the_value_and_answers_the_new_etag()
    {
        _store.Set(Lease, "120", TestClock.DefaultStart);
        _httpContext.Request.Headers.IfMatch = "\"1\"";

        var result = await SetAsync("90");

        Assert.Equal("90", result.Value!.Value);
        Assert.Equal("\"2\"", _httpContext.Response.Headers.ETag.ToString());
        Assert.Equal(SettingsEndpoints.PrivateNoCache, _httpContext.Response.Headers.CacheControl.ToString());
        Assert.Equal("90", (await _store.ReadAllAsync(CancellationToken.None))[Lease]);
    }



    [Fact]
    public async Task SetAsync_when_nothing_is_stored_and_If_Match_is_0_stores_the_first_value()
    {
        _httpContext.Request.Headers.IfMatch = "\"0\"";

        var result = await SetAsync("120");

        Assert.Equal(1, result.Value!.Version);
        Assert.Equal("\"1\"", _httpContext.Response.Headers.ETag.ToString());
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    public async Task SetAsync_when_If_Match_is_missing_or_any_throws_precondition_required(string? ifMatch)
    {
        if (ifMatch is not null)
        {
            _httpContext.Request.Headers.IfMatch = ifMatch;
        }

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => SetAsync("120"));

        Assert.Same(PreconditionErrors.Required, thrown.Code);
        Assert.Empty(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Theory]
    [InlineData("W/\"0\"")]
    [InlineData("0")]
    [InlineData("\"1\"")]
    public async Task SetAsync_when_If_Match_is_not_the_current_version_throws_precondition_failed(string ifMatch)
    {
        _httpContext.Request.Headers.IfMatch = ifMatch;

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => SetAsync("120"));

        Assert.Same(PreconditionErrors.Failed, thrown.Code);
        Assert.Empty(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Fact]
    public async Task SetAsync_when_the_value_is_below_the_floor_throws_value_invalid()
    {
        _httpContext.Request.Headers.IfMatch = "\"0\"";

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => SetAsync("59"));

        Assert.Same(SettingErrors.ValueInvalid, thrown.Code);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, thrown.Code.Status);
    }



    private Task<Ok<SettingResponse>> SetAsync(string value)
    {
        return SettingsEndpoints.SetAsync(Lease, new SetSettingRequest(value), _service, _httpContext.Request, _httpContext.Response, CancellationToken.None);
    }



    private Task<Results<Ok<SettingResponse>, StatusCodeHttpResult>> GetAsync(string? ifNoneMatch)
    {
        if (ifNoneMatch is not null)
        {
            _httpContext.Request.Headers.IfNoneMatch = ifNoneMatch;
        }

        return SettingsEndpoints.GetAsync(Lease, _service, _httpContext.Request, _httpContext.Response, CancellationToken.None);
    }
}
