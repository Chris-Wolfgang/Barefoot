using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IRunService"/> over HTTP: the worker's side of a run. Every call is signed in, and the
/// API's answers come back as <see cref="ApiCallException"/>.
/// </summary>
/// <remarks>
/// None of these calls names a version, so the transport sends one again only when it provably never
/// reached the API. A claim whose answer was lost is not repeated: its lease runs out and the work is
/// claimed again later.
/// </remarks>
public sealed class RunClient : IRunService
{
    private readonly ApiTransport _transport;



    internal RunClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("startRun")]
    public Task<RunResponse> StartAsync(StartRunRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync(HttpMethod.Post, "runs", () => JsonContent.Create(request, ContractsJson.Default.StartRunRequest), version: null, ContractsJson.Default.RunResponse, cancellationToken);
    }



    /// <inheritdoc />
    /// <remarks>The API answers <c>run.nothing_to_resume</c> when no run is unfinished; that is <see langword="null"/> here.</remarks>
    [Operation("resumeRun")]
    public async Task<RunResponse?> ResumeAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _transport
                .SendAsync(HttpMethod.Post, "runs/resume", body: null, version: null, ContractsJson.Default.RunResponse, cancellationToken)
                .ConfigureAwait(false);
        }
        // Stryker disable once Block : without the block Stryker returns default, which is the null it returns.
        catch (ApiCallException failure) when (string.Equals(failure.Problem?.Code, RunErrors.NothingToResume.Name, StringComparison.Ordinal))
        {
            return null;
        }
    }



    /// <inheritdoc />
    [Operation("claimLookup")]
    public Task<ClaimedLookup?> ClaimLookupAsync(Guid runId, ClaimRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendOrNoneAsync(HttpMethod.Post, RunOf(runId) + "/requests/claim", () => Claim(request), ContractsJson.Default.ClaimedLookup, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("reportRooms")]
    public Task ReportRoomsAsync(Guid runId, Guid requestId, RoomsResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);

        return _transport.SendAsync(HttpMethod.Post, RunOf(runId) + "/requests/" + requestId.ToString() + "/result", () => JsonContent.Create(result, ContractsJson.Default.RoomsResult), version: null, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("claimFlightSet")]
    public Task<ClaimedFlightSet?> ClaimFlightSetAsync(Guid runId, ClaimRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendOrNoneAsync(HttpMethod.Post, RunOf(runId) + "/flight-sets/claim", () => Claim(request), ContractsJson.Default.ClaimedFlightSet, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("reportFlights")]
    public Task ReportFlightsAsync(Guid runId, Guid flightSetId, FlightsResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);

        return _transport.SendAsync(HttpMethod.Post, RunOf(runId) + "/flight-sets/" + flightSetId.ToString() + "/result", () => JsonContent.Create(result, ContractsJson.Default.FlightsResult), version: null, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("completeSearch")]
    public Task<SearchRunResponse> CompleteSearchAsync(Guid runId, Guid searchId, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, RunOf(runId) + "/searches/" + searchId.ToString() + "/complete", body: null, version: null, ContractsJson.Default.SearchRunResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("abortRun")]
    public Task AbortAsync(Guid runId, AbortRunRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync(HttpMethod.Post, RunOf(runId) + "/abort", () => JsonContent.Create(request, ContractsJson.Default.AbortRunRequest), version: null, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("finishRun")]
    public Task<RunResponse> FinishAsync(Guid runId, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, RunOf(runId) + "/finish", body: null, version: null, ContractsJson.Default.RunResponse, cancellationToken);
    }



    private static string RunOf(Guid runId)
    {
        return "runs/" + runId.ToString();
    }



    private static JsonContent Claim(ClaimRequest request)
    {
        return JsonContent.Create(request, ContractsJson.Default.ClaimRequest);
    }
}
