using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Takes what a worker reports for a piece of work it claimed (ADR 0003; DESIGN §5). Reporting is
/// safe to repeat: the row itself is the record of what was reported (ADR 0012 §4).
/// </summary>
public sealed class RunResults
{
    private readonly IRunStore _store;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The runs.</param>
    /// <param name="clock">The clock.</param>
    public RunResults(IRunStore store, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _clock = clock;
    }



    /// <summary>
    /// Stores what a room lookup found, that the site does not offer the stay, or that it failed.
    /// The same result reported again changes nothing.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="requestId">The request that was claimed.</param>
    /// <param name="result">The rooms, the error or what the site said, with the attempt token of the claim.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.ResultInvalid"/>: the result does not say exactly one thing.
    /// <see cref="RunErrors.WorkNotFound"/>: the run has no such lookup.
    /// <see cref="RunErrors.ResultConflict"/>: a different result is stored for the attempt.
    /// <see cref="RunErrors.AttemptSuperseded"/>: the attempt is not the current one, or its lease ran out.
    /// </exception>
    public async Task ReportRoomsAsync
    (
        Guid runId,
        Guid requestId,
        RoomsResult result,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Statement : ResultBody.StatusOf on the next line throws the same exception for the same parameter.
        ArgumentNullException.ThrowIfNull(result);

        var status = ResultBody.StatusOf(result) ?? throw new ErrorCodeException(RunErrors.ResultInvalid);
        var hash = ResultBody.Sha256Of(result);
        var now = _clock.GetUtcNow();
        var row = await _store
            .ReadLookupAttemptAsync(runId, requestId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.WorkNotFound, requestId, runId);

        if (!IsToBeStored(row, result.Attempt, hash, now))
        {
            return;
        }

        var isStored = await _store
            .StoreRoomsAsync
            (
                new RoomsToStore
                {
                    RunId = runId,
                    RequestId = requestId,
                    Attempt = result.Attempt,
                    Status = status,
                    ResultSha256 = hash,
                    CapturedUtc = now,
                    Note = NoteOf(status == WorkStatus.Failed ? result.Error : result.NotAvailable),
                    Rooms = status == WorkStatus.Succeeded ? result.Rooms! : [],
                    SkippedPrices = result.SkippedPrices ?? [],
                },
                cancellationToken
            )
            .ConfigureAwait(false);

        if (!isStored)
        {
            var after = await _store
                .ReadLookupAttemptAsync(runId, requestId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new ErrorCodeException(RunErrors.WorkNotFound, requestId, runId);

            AnswerOvertaken(after, result.Attempt, hash, now);
        }
    }



    /// <summary>
    /// Stores the round trips a flight-set lookup found, that the site offers none, or that it
    /// failed. The same result reported again changes nothing.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="flightSetId">The flight set that was claimed.</param>
    /// <param name="result">The round trips, the error or what the site said, with the attempt token of the claim.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.ResultInvalid"/>: the result does not say exactly one thing.
    /// <see cref="RunErrors.WorkNotFound"/>: the run has no such flight set.
    /// <see cref="RunErrors.ResultConflict"/>: a different result is stored for the attempt.
    /// <see cref="RunErrors.AttemptSuperseded"/>: the attempt is not the current one, or its lease ran out.
    /// </exception>
    public async Task ReportFlightsAsync
    (
        Guid runId,
        Guid flightSetId,
        FlightsResult result,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Statement : ResultBody.StatusOf on the next line throws the same exception for the same parameter.
        ArgumentNullException.ThrowIfNull(result);

        var status = ResultBody.StatusOf(result) ?? throw new ErrorCodeException(RunErrors.ResultInvalid);
        var hash = ResultBody.Sha256Of(result);
        var now = _clock.GetUtcNow();
        var row = await _store
            .ReadFlightSetAttemptAsync(runId, flightSetId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.WorkNotFound, flightSetId, runId);

        if (!IsToBeStored(row, result.Attempt, hash, now))
        {
            return;
        }

        var isStored = await _store
            .StoreFlightsAsync
            (
                new FlightsToStore
                {
                    RunId = runId,
                    FlightSetId = flightSetId,
                    Attempt = result.Attempt,
                    Status = status,
                    ResultSha256 = hash,
                    CapturedUtc = now,
                    Note = NoteOf(status == WorkStatus.Failed ? result.Error : result.NotAvailable),
                    Options = status == WorkStatus.Succeeded ? result.Options! : [],
                    SkippedPrices = result.SkippedPrices ?? [],
                },
                cancellationToken
            )
            .ConfigureAwait(false);

        if (!isStored)
        {
            var after = await _store
                .ReadFlightSetAttemptAsync(runId, flightSetId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new ErrorCodeException(RunErrors.WorkNotFound, flightSetId, runId);

            AnswerOvertaken(after, result.Attempt, hash, now);
        }
    }



    /// <summary>
    /// Whether a result is the first for the current attempt. A repeat of the stored result is not
    /// stored again; anything else is refused.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// A different result is stored for the attempt, or the attempt is not the current one.
    /// </exception>
    private static bool IsToBeStored
    (
        WorkAttempt row,
        Guid attempt,
        string hash,
        DateTimeOffset now
    )
    {
        var verdict = ResultAcceptance.Decide
        (
            new AttemptState(row.Attempt, row.LeaseExpiresUtc, row.ResultSha256),
            attempt,
            hash,
            now
        );

        return verdict switch
        {
            ResultVerdict.Store => true,
            ResultVerdict.Repeat => false,
            ResultVerdict.Conflict => throw new ErrorCodeException(RunErrors.ResultConflict),
            _ => throw new ErrorCodeException(RunErrors.AttemptSuperseded),
        };
    }



    /// <summary>
    /// The answer for a result the store did not write because the row changed after it was read:
    /// the answer the row gives now. A retry that lost to the same result changes nothing; a
    /// different result or a newer attempt is refused as it would have been.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// A different result is stored for the attempt, or the attempt is not the current one.
    /// </exception>
    private static void AnswerOvertaken
    (
        WorkAttempt row,
        Guid attempt,
        string hash,
        DateTimeOffset now
    )
    {
        if (IsToBeStored(row, attempt, hash, now))
        {
            // The row says the result could be stored after all: it changed twice. The worker
            // reports again and is answered from what is stored then.
            throw new ErrorCodeException(RunErrors.AttemptSuperseded);
        }
    }



    /// <summary>
    /// The note as the row keeps it: without the spaces around it, and no longer than the column.
    /// </summary>
    private static string? NoteOf(string? text)
    {
        var note = text?.Trim();

        return note?[..Math.Min(note.Length, RoomsToStore.MaxNoteLength)];
    }
}
