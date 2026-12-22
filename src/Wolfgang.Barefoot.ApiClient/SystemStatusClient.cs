using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="ISystemStatusService"/> over HTTP. Both calls are signed in, and the API's answers come
/// back as <see cref="ApiCallException"/>.
/// </summary>
public sealed class SystemStatusClient : ISystemStatusService
{
    private readonly ApiTransport _transport;



    internal SystemStatusClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("getSystemDashboard")]
    public Task<SystemDashboardResponse> GetDashboardAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("system/dashboard", ContractsJson.Default.SystemDashboardResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getRunning")]
    public Task<RunningResponse> GetRunningAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("system/running", ContractsJson.Default.RunningResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getDatabaseStatus")]
    public Task<DatabaseStatusResponse> GetDatabaseStatusAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("system/database", ContractsJson.Default.DatabaseStatusResponse, signedIn: true, cancellationToken);
    }
}
