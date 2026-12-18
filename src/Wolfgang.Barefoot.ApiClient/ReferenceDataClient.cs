using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IReferenceDataService"/> over HTTP. Every call is signed in; a change sends its version
/// as <c>If-Match</c>, and the API's answers come back as <see cref="ApiCallException"/>.
/// </summary>
public sealed class ReferenceDataClient : IReferenceDataService
{
    private readonly ApiTransport _transport;



    internal ReferenceDataClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("getCatalogStatus")]
    public Task<CatalogStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("catalog/status", ContractsJson.Default.CatalogStatusResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listResorts")]
    public Task<Page<ResortResponse>> ListResortsAsync(string? find, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of("resorts", [("find", find), .. Query.PageOf(page)]);

        return _transport.GetAsync(path, ContractsJson.Default.PageResortResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("updateResort")]
    public Task<ResortResponse> UpdateResortAsync(Guid id, long version, UpdateResortRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync
        (
            HttpMethod.Put,
            "resorts/" + id.ToString(),
            () => JsonContent.Create(request, ContractsJson.Default.UpdateResortRequest),
            version,
            ContractsJson.Default.ResortResponse,
            cancellationToken
        );
    }



    /// <inheritdoc />
    [Operation("listAirports")]
    public Task<Page<AirportResponse>> ListAirportsAsync(string? find, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of("airports", [("find", find), .. Query.PageOf(page)]);

        return _transport.GetAsync(path, ContractsJson.Default.PageAirportResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("setAirportTimeZone")]
    public Task<AirportResponse> SetAirportTimeZoneAsync(Guid id, long version, SetAirportTimeZoneRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync
        (
            HttpMethod.Put,
            "airports/" + id.ToString() + "/time-zone",
            () => JsonContent.Create(request, ContractsJson.Default.SetAirportTimeZoneRequest),
            version,
            ContractsJson.Default.AirportResponse,
            cancellationToken
        );
    }



    /// <inheritdoc />
    [Operation("listVocabulary")]
    public Task<Page<VocabularyValueResponse>> ListVocabularyAsync(VocabularyKind? kind, string? find, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of("vocabulary", [("kind", kind?.ToString()), ("find", find), .. Query.PageOf(page)]);

        return _transport.GetAsync(path, ContractsJson.Default.PageVocabularyValueResponse, signedIn: true, cancellationToken);
    }
}
