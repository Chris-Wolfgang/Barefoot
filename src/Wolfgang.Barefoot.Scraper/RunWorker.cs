using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Pacing;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// Works one run through the API (ADR 0003; DESIGN §5): starts it or resumes the last unfinished
/// one, claims the room lookups one at a time and then the flight sets, does each on the site,
/// reports each result, completes the searches and finishes the run. A tripped breaker aborts the
/// run instead (Barefoot#78).
/// </summary>
/// <remarks>
/// The stop token only reaches the site and the pauses between lookups (Barefoot#87): once it is
/// cancelled the lookup in hand ends, what was found is reported, and the run is finished, so a
/// <c>run --resume</c> later claims only what is left (Barefoot#79). The calls to the API are never
/// cancelled by it; a second Ctrl+C ends the process.
/// </remarks>
/// <param name="runs">The run calls of the API.</param>
/// <param name="site">Does the lookups.</param>
/// <param name="worker">The name the claims are made under, which is also the run's trigger.</param>
/// <param name="clock">The clock the pauses between lookups wait on.</param>
/// <param name="log">Where each lookup and each decision is logged.</param>
internal sealed class RunWorker(IRunService runs, ILookupSite site, string worker, TimeProvider clock, ILogger log)
{
    /// <summary>How many times a lookup that threw is tried again before it is reported as failed.</summary>
    internal const int Retries = 2;

    /// <summary>How many lookups in a row must fail on the site to trip the breaker.</summary>
    internal const int FailuresToTrip = 10;



    /// <summary>
    /// Works the run to its end.
    /// </summary>
    /// <param name="resume">Whether to go on with the last unfinished run instead of starting one.</param>
    /// <param name="stop">Cancelled when the operator asks the scraper to stop.</param>
    /// <returns>How the run ended, or <see langword="null"/> when <paramref name="resume"/> found nothing to resume.</returns>
    public async Task<RunReport?> RunAsync(bool resume, CancellationToken stop)
    {
        var run = resume
            ? await runs.ResumeAsync(CancellationToken.None).ConfigureAwait(false)
            : await runs.StartAsync(new StartRunRequest(worker), CancellationToken.None).ConfigureAwait(false);

        if (run is null)
        {
            return null;
        }

        log.LogInformation("run {Run}: {Searches} searches", run.Id, run.SearchIds.Count);

        using var stopping = stop.Register
        (
            () => log.LogWarning("Stopping after the current lookup. Press Ctrl+C again to stop at once.")
        );

        var shift = new Shift(run.Id, new LookupPacer(run.Worker, clock), new LookupBreaker(FailuresToTrip), stop);

        var rooms = new WorkTally();
        var flights = new WorkTally();

        var ending = await WorkAsync(shift, Rooms, rooms).ConfigureAwait(false);
        if (ending == RunEnd.Done)
        {
            ending = await WorkAsync(shift, Flights, flights).ConfigureAwait(false);
        }

        var status = await EndAsync(run, ending, shift).ConfigureAwait(false);

        return new RunReport(run.Id, ending, status, rooms, flights);
    }



    private WorkKind<ClaimedLookup, RoomsResult> Rooms => new
    (
        "room lookup",
        (runId, claim) => runs.ClaimLookupAsync(runId, claim, CancellationToken.None),
        RoomLookupResults.Refused,
        site.LookUpRoomsAsync,
        RoomLookupResults.Failed,
        (runId, lookup, result) => runs.ReportRoomsAsync(runId, lookup.RequestId, result, CancellationToken.None),
        result => result.Error
    );



    private WorkKind<ClaimedFlightSet, FlightsResult> Flights => new
    (
        "flight set",
        (runId, claim) => runs.ClaimFlightSetAsync(runId, claim, CancellationToken.None),
        FlightLookupResults.Refused,
        site.LookUpFlightsAsync,
        FlightLookupResults.Failed,
        (runId, flightSet, result) => runs.ReportFlightsAsync(runId, flightSet.FlightSetId, result, CancellationToken.None),
        result => result.Error
    );



    private static bool Is(ApiCallException failure, Core.Keys.ErrorCode code)
    {
        return string.Equals(failure.Problem?.Code, code.Name, StringComparison.Ordinal);
    }



    /// <summary>
    /// Claims, does and reports one kind of work until none is left, the operator stops, the API
    /// says the run is no longer in progress, or the breaker trips.
    /// </summary>
    private async Task<RunEnd> WorkAsync<TClaim, TResult>(Shift shift, WorkKind<TClaim, TResult> kind, WorkTally tally)
        where TClaim : class
        where TResult : class
    {
        var claim = new ClaimRequest(worker);

        while (!shift.Stop.IsCancellationRequested)
        {
            TClaim? claimed;
            try
            {
                claimed = await kind.Claim(shift.RunId, claim).ConfigureAwait(false);
            }
            catch (ApiCallException failure) when (Is(failure, RunErrors.NotInProgress))
            {
                log.LogWarning(failure, "The run {Run} was ended elsewhere: {Reason}", shift.RunId, failure.Message);

                return RunEnd.EndedByApi;
            }

            if (claimed is null)
            {
                return RunEnd.Done;
            }

            var (result, onSite, failureKind) = await LookUpAsync(shift, kind, claimed).ConfigureAwait(false);
            if (result is null)
            {
                return RunEnd.Stopped;
            }

            if (!await ReportAsync(shift, kind, claimed, result).ConfigureAwait(false))
            {
                return RunEnd.EndedByApi;
            }

            if (Count(shift, tally, kind.ErrorOf(result), onSite, failureKind))
            {
                return RunEnd.Tripped;
            }
        }

        return RunEnd.Stopped;
    }



    /// <summary>
    /// Does one claimed lookup: the result of a claim that cannot be typed into the site, or of the
    /// site with its retries. <see langword="null"/> when the operator stopped the lookup; nothing is
    /// reported for it.
    /// </summary>
    /// <returns>
    /// The result; whether the site was asked, so that its error counts for the breaker; and the kind
    /// of trouble the last try met when the lookup threw, which an abort names.
    /// </returns>
    private static async Task<(TResult? Result, bool OnSite, AbortKind? FailureKind)> LookUpAsync<TClaim, TResult>(Shift shift, WorkKind<TClaim, TResult> kind, TClaim claimed)
        where TClaim : class
        where TResult : class
    {
        if (kind.Refused(claimed) is { } refused)
        {
            return (refused, false, null);
        }

        try
        {
            var found = await LookupRetries
                .RunAsync(token => kind.LookUp(claimed, token), Retries, shift.Pacer, shift.Stop)
                .ConfigureAwait(false);

            return (found, true, null);
        }
#pragma warning disable CA1031 // Whatever the site threw is the lookup's error, reported to the API (Barefoot#87).
        catch (Exception exception)
#pragma warning restore CA1031
        {
            return (kind.Failed(claimed, exception, shift.Stop), true, FailureKinds.Of(exception));
        }
    }



    /// <summary>
    /// Reports one result. A result for an attempt the API no longer holds is dropped with a
    /// warning: its lease ran out and the work went back to be claimed again (ADR 0003).
    /// </summary>
    /// <returns><see langword="false"/> when the API says the run is no longer in progress.</returns>
    private async Task<bool> ReportAsync<TClaim, TResult>(Shift shift, WorkKind<TClaim, TResult> kind, TClaim claimed, TResult result)
        where TClaim : class
        where TResult : class
    {
        try
        {
            await kind.Report(shift.RunId, claimed, result).ConfigureAwait(false);

            log.LogInformation("{Kind} reported: {Error}", kind.Name, kind.ErrorOf(result) ?? "found");
        }
        catch (ApiCallException failure) when (Is(failure, RunErrors.AttemptSuperseded))
        {
            log.LogWarning(failure, "A {Kind} was not stored: {Reason}", kind.Name, failure.Message);
        }
        catch (ApiCallException failure) when (Is(failure, RunErrors.NotInProgress))
        {
            log.LogWarning(failure, "The run {Run} was ended elsewhere: {Reason}", shift.RunId, failure.Message);

            return false;
        }

        return true;
    }



    /// <summary>
    /// Counts one reported lookup and tells the breaker how the site did. A claim refused before
    /// the site was asked says nothing about the site.
    /// </summary>
    /// <returns>Whether the breaker has tripped.</returns>
    private static bool Count(Shift shift, WorkTally tally, string? error, bool onSite, AbortKind? failureKind)
    {
        tally.Reported++;
        if (error is not null)
        {
            tally.Failed++;
        }

        if (!onSite)
        {
            return false;
        }

        if (error is null)
        {
            shift.Breaker.LookupSucceeded();

            return false;
        }

        shift.Breaker.LookupFailed();
        shift.LastError = error;
        shift.LastKind = failureKind;

        return shift.Breaker.IsTripped;
    }



    /// <summary>
    /// Ends the run as the work ended: aborts it when the breaker tripped, completes every search
    /// and finishes it when the work is done, and finishes it when the operator stopped.
    /// </summary>
    /// <returns>The status the API derived, or <see langword="null"/> when it was not finished here.</returns>
    private async Task<RunStatus?> EndAsync(RunResponse run, RunEnd ending, Shift shift)
    {
        if (ending == RunEnd.EndedByApi)
        {
            return null;
        }

        if (ending == RunEnd.Tripped)
        {
            var reason = $"{FailuresToTrip} lookups in a row failed on the site. The last: {shift.LastError}";
            log.LogWarning("The breaker tripped: {Reason}", reason);

            await runs
                .AbortAsync(run.Id, new AbortRunRequest(reason, shift.LastKind), CancellationToken.None)
                .ConfigureAwait(false);

            return null;
        }

        if (ending == RunEnd.Done)
        {
            await CompleteAsync(run).ConfigureAwait(false);
        }

        var finished = await runs
            .FinishAsync(run.Id, CancellationToken.None)
            .ConfigureAwait(false);

        return finished.Status;
    }



    /// <summary>
    /// Completes every search of the run, which stores its digest. A search the API says still has
    /// work waiting is left with a warning; a resume completes it.
    /// </summary>
    private async Task CompleteAsync(RunResponse run)
    {
        foreach (var searchId in run.SearchIds)
        {
            try
            {
                await runs
                    .CompleteSearchAsync(run.Id, searchId, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (ApiCallException failure) when (Is(failure, RunErrors.SearchNotSettled))
            {
                log.LogWarning(failure, "The search {Search} was not completed: {Reason}", searchId, failure.Message);
            }
        }
    }



    /// <summary>What the lookups of one run share: the pacer, the breaker and the stop.</summary>
    private sealed class Shift(Guid runId, LookupPacer pacer, LookupBreaker breaker, CancellationToken stop)
    {
        public Guid RunId { get; } = runId;



        public LookupPacer Pacer { get; } = pacer;



        public LookupBreaker Breaker { get; } = breaker;



        public CancellationToken Stop { get; } = stop;



        /// <summary>The error of the last lookup that failed on the site, which an abort names.</summary>
        public string? LastError { get; set; }



        /// <summary>The kind of trouble the last lookup that failed on the site met, when it threw and the kind can be told.</summary>
        public AbortKind? LastKind { get; set; }
    }



    /// <summary>How one kind of work is claimed, done, read and reported.</summary>
    private sealed record WorkKind<TClaim, TResult>
    (
        string Name,
        Func<Guid, ClaimRequest, Task<TClaim?>> Claim,
        Func<TClaim, TResult?> Refused,
        Func<TClaim, CancellationToken, Task<TResult>> LookUp,
        Func<TClaim, Exception, CancellationToken, TResult?> Failed,
        Func<Guid, TClaim, TResult, Task> Report,
        Func<TResult, string?> ErrorOf
    )
        where TClaim : class
        where TResult : class;
}
