using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="ISettingService"/> over HTTP. Every call is signed in; a change names its version as
/// <c>If-Match</c>, and the API's answers come back as <see cref="ApiCallException"/>.
/// </summary>
public sealed class SettingClient : ISettingService
{
    private readonly ApiTransport _transport;



    internal SettingClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("listSettings")]
    public Task<IReadOnlyList<SettingResponse>> ListAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("settings", ContractsJson.Default.IReadOnlyListSettingResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getSetting")]
    public Task<SettingResponse> GetAsync(string key, CancellationToken cancellationToken)
    {
        return _transport.GetAsync(PathOf(key), ContractsJson.Default.SettingResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("setSetting")]
    public Task<SettingResponse> SetAsync(string key, long version, SetSettingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync
        (
            HttpMethod.Put,
            PathOf(key),
            () => JsonContent.Create(request, ContractsJson.Default.SetSettingRequest),
            version,
            ContractsJson.Default.SettingResponse,
            cancellationToken
        );
    }



    /// <inheritdoc />
    [Operation("resetSetting")]
    public Task ResetAsync(string key, long version, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Delete, PathOf(key), body: null, version, cancellationToken);
    }



    /// <summary>The route of one setting; the key is escaped, since it is the caller's text.</summary>
    private static string PathOf(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return "settings/" + Uri.EscapeDataString(key);
    }
}
