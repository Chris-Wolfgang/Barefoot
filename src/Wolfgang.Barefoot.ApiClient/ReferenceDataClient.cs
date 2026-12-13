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



    /// <summary>
    /// Not served yet: the API has no operation that sets an airport's time zone until Barefoot#657
    /// adds <c>setAirportTimeZone</c>.
    /// </summary>
    /// <param name="id">The airport.</param>
    /// <param name="version">The version the caller read.</param>
    /// <param name="request">The time zone.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>A task that fails with <see cref="NotSupportedException"/>, until the API has the operation.</returns>
    public Task<AirportResponse> SetAirportTimeZoneAsync(Guid id, long version, SetAirportTimeZoneRequest request, CancellationToken cancellationToken)
    {
        return Task.FromException<AirportResponse>(new NotSupportedException("The API has no setAirportTimeZone operation yet."));
    }



    /// <summary>
    /// Not served yet: <c>listVocabulary</c> answers every value of a kind as one list, while this
    /// method asks for a page found by text. The two are reconciled in the API first.
    /// </summary>
    /// <param name="kind">Which kind of value.</param>
    /// <param name="find">Text the values contain.</param>
    /// <param name="page">Which page.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>A task that fails with <see cref="NotSupportedException"/>, until the API serves a page.</returns>
    public Task<Page<VocabularyValueResponse>> ListVocabularyAsync(VocabularyKind? kind, string? find, PageRequest page, CancellationToken cancellationToken)
    {
        return Task.FromException<Page<VocabularyValueResponse>>(new NotSupportedException("The API's listVocabulary answers a list, not a page found by text."));
    }
}
