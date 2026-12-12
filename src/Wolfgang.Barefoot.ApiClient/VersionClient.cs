using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Versioning;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IVersionService"/> over HTTP: which build and contract the API serves.
/// </summary>
public sealed class VersionClient : IVersionService
{
    private readonly ApiTransport _transport;



    internal VersionClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    /// <remarks><c>GET /version</c> is anonymous, so it is sent with no token.</remarks>
    [Operation("getVersion")]
    public Task<VersionResponse> GetVersionAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, cancellationToken);
    }
}
