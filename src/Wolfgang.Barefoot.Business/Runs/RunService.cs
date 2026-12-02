using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// The run lifecycle as a worker drives it (ADR 0003; DESIGN §5), as one service: each operation
/// is the work of the part that owns it.
/// </summary>
public sealed class RunService : IRunService
{
    private readonly RunStarter _starter;

    private readonly RunClaims _claims;

    private readonly RunResults _results;

    private readonly SearchCompletion _completion;

    private readonly RunEnding _ending;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="starter">Starts and resumes runs.</param>
    /// <param name="claims">Hands out the work of a run.</param>
    /// <param name="results">Takes the results of the work.</param>
    /// <param name="completion">Completes a search by storing its digest.</param>
    /// <param name="ending">Finishes and aborts runs.</param>
    public RunService
    (
        RunStarter starter,
        RunClaims claims,
        RunResults results,
        SearchCompletion completion,
        RunEnding ending
    )
    {
        ArgumentNullException.ThrowIfNull(starter);
        ArgumentNullException.ThrowIfNull(claims);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(completion);
        ArgumentNullException.ThrowIfNull(ending);

        _starter = starter;
        _claims = claims;
        _results = results;
        _completion = completion;
        _ending = ending;
    }



    /// <inheritdoc />
    public Task<RunResponse> StartAsync(StartRunRequest request, CancellationToken cancellationToken)
    {
        return _starter.StartAsync(request, cancellationToken);
    }



    /// <inheritdoc />
    public Task<RunResponse?> ResumeAsync(CancellationToken cancellationToken)
    {
        return _starter.ResumeAsync(cancellationToken);
    }



    /// <inheritdoc />
    public Task<ClaimedLookup?> ClaimLookupAsync
    (
        Guid runId,
        ClaimRequest request,
        CancellationToken cancellationToken
    )
    {
        return _claims.ClaimLookupAsync(runId, request, cancellationToken);
    }



    /// <inheritdoc />
    public Task ReportRoomsAsync
    (
        Guid runId,
        Guid requestId,
        RoomsResult result,
        CancellationToken cancellationToken
    )
    {
        return _results.ReportRoomsAsync(runId, requestId, result, cancellationToken);
    }



    /// <inheritdoc />
    public Task<ClaimedFlightSet?> ClaimFlightSetAsync
    (
        Guid runId,
        ClaimRequest request,
        CancellationToken cancellationToken
    )
    {
        return _claims.ClaimFlightSetAsync(runId, request, cancellationToken);
    }



    /// <inheritdoc />
    public Task ReportFlightsAsync
    (
        Guid runId,
        Guid flightSetId,
        FlightsResult result,
        CancellationToken cancellationToken
    )
    {
        return _results.ReportFlightsAsync(runId, flightSetId, result, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchRunResponse> CompleteSearchAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        return _completion.CompleteAsync(runId, searchId, cancellationToken);
    }



    /// <inheritdoc />
    public Task AbortAsync
    (
        Guid runId,
        AbortRunRequest request,
        CancellationToken cancellationToken
    )
    {
        return _ending.AbortAsync(runId, request, cancellationToken);
    }



    /// <inheritdoc />
    public Task<RunResponse> FinishAsync(Guid runId, CancellationToken cancellationToken)
    {
        return _ending.FinishAsync(runId, cancellationToken);
    }
}
