using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IRunMonitorService"/> over HTTP. Both calls are signed in, and the API's answers come
/// back as <see cref="ApiCallException"/>.
/// </summary>
public sealed class RunMonitorClient : IRunMonitorService
{
    private readonly ApiTransport _transport;



    internal RunMonitorClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    /// <remarks>The API answers <c>204</c> when no run is in progress; that is <see langword="null"/> here.</remarks>
    [Operation("getCurrentRun")]
    public Task<RunProgressResponse?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        return _transport.GetOrNoneAsync("runs/current", ContractsJson.Default.RunProgressResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listRuns")]
    public Task<Page<RunHistoryResponse>> ListHistoryAsync(PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        return _transport.GetAsync(Query.Of("runs", Query.PageOf(page)), ContractsJson.Default.PageRunHistoryResponse, signedIn: true, cancellationToken);
    }
}
