using System.Globalization;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.PriceHistory;
using Wolfgang.Barefoot.Core.PriceHistory;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IPriceHistoryService"/> over HTTP. Both calls are signed in, and the API's answers come
/// back as <see cref="ApiCallException"/>.
/// </summary>
public sealed class PriceHistoryClient : IPriceHistoryService
{
    private readonly ApiTransport _transport;



    internal PriceHistoryClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("getPriceHistoryOptions")]
    public Task<PriceHistoryOptionsResponse> GetOptionsAsync(Guid searchId, Guid resortId, CancellationToken cancellationToken)
    {
        var path = Query.Of(HistoryOf(searchId) + "/options", ("resortId", resortId.ToString()));

        return _transport.GetAsync(path, ContractsJson.Default.PriceHistoryOptionsResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getPriceHistory")]
    public Task<PriceHistoryResponse> GetAsync(PriceHistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var path = Query.Of
        (
            HistoryOf(query.SearchId),
            ("resortId", query.ResortId.ToString()),
            ("roomCategoryId", query.RoomCategoryId.ToString()),
            ("checkIn", DateOf(query.CheckIn)),
            ("departureAirportId", query.DepartureAirportId?.ToString()),
            ("from", query.From is { } from ? DateOf(from) : null),
            ("scope", ((int)query.Scope).ToString(CultureInfo.InvariantCulture))
        );

        return _transport.GetAsync(path, ContractsJson.Default.PriceHistoryResponse, signedIn: true, cancellationToken);
    }



    private static string HistoryOf(Guid searchId)
    {
        return "searches/" + searchId.ToString() + "/price-history";
    }



    /// <summary>A date as the contract writes one: <c>yyyy-MM-dd</c>, whatever the culture.</summary>
    private static string DateOf(DateOnly date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
