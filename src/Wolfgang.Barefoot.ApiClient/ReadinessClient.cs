using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.SystemStatus;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// The database's readiness and schema as the API reports them (ADR 0001 §2, §4). No Core interface
/// declares these reads: they are about the API's own state, not a feature's.
/// </summary>
public sealed class ReadinessClient
{
    private readonly ApiTransport _transport;



    internal ReadinessClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <summary>
    /// Where the database stands. Anyone may ask, signed in or not, and the API always answers. The
    /// route is at the API's root, outside the version prefix (ADR 0017 §10).
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The readiness state, with how long and how often it has tried.</returns>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    [Operation("getReadiness")]
    public Task<ReadinessResponse> GetAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAtRootAsync("readiness", ContractsJson.Default.ReadinessResponse, cancellationToken);
    }



    /// <summary>
    /// The schema the database is at and the one this API build expects, for a caller who manages
    /// the settings.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The current and expected migrations, and whether they match.</returns>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    [Operation("getSystemSchema")]
    public Task<SchemaResponse> GetSchemaAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("system/schema", ContractsJson.Default.SchemaResponse, signedIn: true, cancellationToken);
    }
}
