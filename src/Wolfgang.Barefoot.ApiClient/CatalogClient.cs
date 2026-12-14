using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="ICatalogService"/> over HTTP: the scraper hands the API the airports and resorts it
/// read. Both calls are signed in, and the API's answers come back as <see cref="ApiCallException"/>.
/// </summary>
/// <remarks>
/// A refresh names no version, so the transport sends it again only when it provably never reached
/// the API.
/// </remarks>
public sealed class CatalogClient : ICatalogService
{
    private readonly ApiTransport _transport;



    internal CatalogClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("refreshAirports")]
    public Task<CatalogRefreshResponse> RefreshAirportsAsync(AirportSnapshot snapshot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return _transport.SendAsync(HttpMethod.Post, "catalog/airports", () => JsonContent.Create(snapshot, ContractsJson.Default.AirportSnapshot), version: null, ContractsJson.Default.CatalogRefreshResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("refreshResorts")]
    public Task<CatalogRefreshResponse> RefreshResortsAsync(ResortSnapshot snapshot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return _transport.SendAsync(HttpMethod.Post, "catalog/resorts", () => JsonContent.Create(snapshot, ContractsJson.Default.ResortSnapshot), version: null, ContractsJson.Default.CatalogRefreshResponse, cancellationToken);
    }
}
