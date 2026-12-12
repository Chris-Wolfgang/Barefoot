using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IDashboardService"/> over HTTP. Both calls are signed in, and the API's answers come back
/// as <see cref="ApiCallException"/>.
/// </summary>
public sealed class DashboardClient : IDashboardService
{
    private readonly ApiTransport _transport;



    internal DashboardClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("getDashboard")]
    public Task<DashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("dashboard", ContractsJson.Default.DashboardResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listRecentResults")]
    public Task<IReadOnlyList<RecentResultResponse>> ListRecentResultsAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("dashboard/recent-results", ContractsJson.Default.IReadOnlyListRecentResultResponse, signedIn: true, cancellationToken);
    }
}
