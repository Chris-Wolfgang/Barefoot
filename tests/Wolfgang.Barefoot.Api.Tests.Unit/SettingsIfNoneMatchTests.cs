using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /settings/{key}</c> reads <c>If-None-Match</c> as <c>/searches/{id}</c> and <c>/users/*</c> do
/// (RFC 9110 §13.1.2): weak tags, lists and <c>*</c> all count, and tags compare as opaque strings (#887).
/// </summary>
public sealed class SettingsIfNoneMatchTests : IDisposable
{
    private const string Lease = "run.lease_seconds";

    private readonly InMemorySettingStore _store = new();

    private readonly SettingCache _cache = new();

    private readonly SettingService _service;

    private readonly DefaultHttpContext _httpContext = new();



    public SettingsIfNoneMatchTests()
    {
        _service = new SettingService(BarefootSettings.Registry, _store, _cache, new TestCaller { PersonId = Guid.NewGuid() }, TestClock.Create());
        _store.Set(Lease, "120", TestClock.DefaultStart);
    }



    public void Dispose()
    {
        _cache.Dispose();
    }



    [Theory]
    [InlineData("W/\"1\"")]
    [InlineData("\"0\", \"1\"")]
    [InlineData("W/\"0\", W/\"1\"")]
    [InlineData("\"0\", *")]
    [InlineData("*")]
    public async Task GetAsync_when_If_None_Match_names_the_current_version_in_any_form_answers_304(string ifNoneMatch)
    {
        var result = await GetAsync(ifNoneMatch);

        var status = Assert.IsType<StatusCodeHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status304NotModified, status.StatusCode);
        Assert.Equal("\"1\"", _httpContext.Response.Headers.ETag.ToString());
    }



    [Theory]
    [InlineData("\"01\"")]
    [InlineData("\"0\", \"2\"")]
    [InlineData("W/\"2\"")]
    [InlineData("1")]
    public async Task GetAsync_when_If_None_Match_names_no_current_tag_gives_the_setting(string ifNoneMatch)
    {
        var result = await GetAsync(ifNoneMatch);

        var ok = Assert.IsType<Ok<SettingResponse>>(result.Result);
        Assert.Equal("120", ok.Value!.Value);
    }



    private Task<Results<Ok<SettingResponse>, StatusCodeHttpResult>> GetAsync(string ifNoneMatch)
    {
        _httpContext.Request.Headers.IfNoneMatch = ifNoneMatch;

        return SettingsEndpoints.GetAsync(Lease, _service, _httpContext.Request, _httpContext.Response, CancellationToken.None);
    }
}
