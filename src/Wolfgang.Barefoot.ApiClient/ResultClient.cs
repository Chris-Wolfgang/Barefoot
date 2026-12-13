using System.Globalization;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IResultService"/> over HTTP. Every call is signed in, and the API's answers come back as
/// <see cref="ApiCallException"/>.
/// </summary>
public sealed class ResultClient : IResultService
{
    private readonly ApiTransport _transport;



    internal ResultClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("listSearchRuns")]
    public Task<Page<ResultRunResponse>> ListRunsAsync(Guid searchId, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of("searches/" + searchId.ToString() + "/runs", Query.PageOf(page));

        return _transport.GetAsync(path, ContractsJson.Default.PageResultRunResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getResultSummary")]
    public Task<ResultSummaryResponse> GetSummaryAsync(Guid searchRunId, CancellationToken cancellationToken)
    {
        return _transport.GetAsync("results/" + searchRunId.ToString() + "/summary", ContractsJson.Default.ResultSummaryResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listResults")]
    public Task<Page<ResultRowResponse>> ListAsync(Guid searchRunId, ResultScope scope, string? find, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of
        (
            "results/" + searchRunId.ToString(),
            [
                // The document gives the scope as its number.
                ("scope", ((int)scope).ToString(CultureInfo.InvariantCulture)),
                ("find", find),
                .. Query.PageOf(page),
            ]
        );

        return _transport.GetAsync(path, ContractsJson.Default.PageResultRowResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listFlightOptions")]
    public Task<Page<FlightOptionResponse>> ListFlightOptionsAsync(Guid flightSetId, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of("flight-sets/" + flightSetId.ToString() + "/options", Query.PageOf(page));

        return _transport.GetAsync(path, ContractsJson.Default.PageFlightOptionResponse, signedIn: true, cancellationToken);
    }
}
