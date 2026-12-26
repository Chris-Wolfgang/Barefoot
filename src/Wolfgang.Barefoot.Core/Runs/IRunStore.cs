using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The runs and what they are made from, as the run lifecycle needs them (ADR 0003; DESIGN §5).
/// </summary>
/// <remarks>
/// The store decides nothing. Which searches a run covers, whether a run may start and how it ended
/// are worked out by the caller.
/// </remarks>
public interface IRunStore
{
    /// <summary>
    /// Every active search, in the order they were created, with each resort as the catalog knows it now.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<ActiveSearch>> ReadActiveSearchesAsync(CancellationToken cancellationToken);



    /// <summary>
    /// The run that was started last, or <see langword="null"/> when there is no run.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<RunState?> ReadLastRunAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Creates a run in progress with its whole work list, and closes the earlier run it names, in
    /// one transaction. An earlier run that is still in progress ends as
    /// <see cref="NewRun.EarlierRunClosure"/> says, as <see cref="CloseAsync"/> would end it; one
    /// that is finished stays as it is.
    /// </summary>
    /// <param name="run">What the run is created from.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The id of the new run.</returns>
    /// <exception cref="ArgumentException">
    /// The closure of the earlier run is missing while that run is in progress, or it names another run.
    /// </exception>
    Task<Guid> CreateAsync(NewRun run, CancellationToken cancellationToken);



    /// <summary>
    /// Where a run stands, or <see langword="null"/> when there is no such run.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<RunStatus?> ReadStatusAsync(Guid runId, CancellationToken cancellationToken);



    /// <summary>
    /// Leases the next room lookup of a run to a worker, or returns <see langword="null"/> when none
    /// can be claimed. The lookup that is handed out is one that waits and that nobody holds a live
    /// lease on; among those, the one with the highest run order.
    /// </summary>
    /// <param name="claim">Who claims, in which run and until when.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<ClaimedLookup?> ClaimLookupAsync(WorkClaim claim, CancellationToken cancellationToken);



    /// <summary>
    /// Leases the next flight set of a run to a worker, or returns <see langword="null"/> when none
    /// can be claimed: one that waits and that nobody holds a live lease on.
    /// </summary>
    /// <param name="claim">Who claims, in which run and until when.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<ClaimedFlightSet?> ClaimFlightSetAsync(WorkClaim claim, CancellationToken cancellationToken);



    /// <summary>
    /// Where the work of a run stands. A run that does not exist has no work.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<RunWork> ReadWorkAsync(Guid runId, CancellationToken cancellationToken);



    /// <summary>
    /// Ends a run: its status, the outcome of each of its searches, and the release of every lease
    /// still held in it, in one transaction.
    /// </summary>
    /// <param name="closure">How the run ends.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task CloseAsync(RunClosure closure, CancellationToken cancellationToken);



    /// <summary>
    /// What a room lookup of a run says about its attempt, or <see langword="null"/> when the run
    /// has no such lookup.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="requestId">The room lookup.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<WorkAttempt?> ReadLookupAttemptAsync
    (
        Guid runId,
        Guid requestId,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Stores the result of a room lookup: where it stands, the hash of the result, the rooms with
    /// their categories and vocabulary values, and the release of its lease. One transaction.
    /// </summary>
    /// <param name="rooms">The result.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see langword="false"/>, with nothing stored, when the lookup no longer says the attempt of the
    /// result or already has a result: something was stored since the caller read the attempt.
    /// </returns>
    Task<bool> StoreRoomsAsync(RoomsToStore rooms, CancellationToken cancellationToken);



    /// <summary>
    /// What a flight set of a run says about its attempt, or <see langword="null"/> when the run
    /// has no such flight set.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="flightSetId">The flight set.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<WorkAttempt?> ReadFlightSetAttemptAsync
    (
        Guid runId,
        Guid flightSetId,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Stores the result of a flight-set lookup: where it stands, the hash of the result, the round
    /// trips with their two directions and legs, and the release of its lease. One transaction.
    /// The airfare of a round trip is its total less the price of the room the total includes; a
    /// round trip whose room has no price is not stored (DESIGN §6).
    /// </summary>
    /// <param name="flights">The result.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see langword="false"/>, with nothing stored, when the flight set no longer says the attempt
    /// of the result or already has a result: something was stored since the caller read the attempt.
    /// </returns>
    Task<bool> StoreFlightsAsync(FlightsToStore flights, CancellationToken cancellationToken);



    /// <summary>
    /// Puts a run back in progress so that a worker can go on with it (ADR 0019): the work that
    /// failed waits again, every lease is given back, and each search is in progress again. One
    /// transaction.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="resumedUtc">The instant of the resume.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task ReopenAsync
    (
        Guid runId,
        DateTimeOffset resumedUtc,
        CancellationToken cancellationToken
    );
}
