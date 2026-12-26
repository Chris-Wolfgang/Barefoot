using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Issues;

namespace Wolfgang.Barefoot.Data.Runs;

/// <summary>
/// The runs in the database, and the searches a run is made from (DESIGN §5 and §8).
/// </summary>
public sealed class RunStore : IRunStore
{
    /// <summary>
    /// How often a claim is tried before the loss of a race is given to the caller. A worker claims
    /// one row at a time, so losing this often in a row means something else is wrong.
    /// </summary>
    private const int MaxClaimTries = 3;

    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read through.</param>
    public RunStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">An active search has no usable check-in window.</exception>
    public async Task<IReadOnlyList<ActiveSearch>> ReadActiveSearchesAsync(CancellationToken cancellationToken)
    {
        var searches = await _context
            .SearchMatrices
            .AsNoTracking()
            .Where(search => search.Status == SearchStatus.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var resorts = await _context
            .SearchResorts
            .AsNoTracking()
            .Join
            (
                _context.Resorts,
                link => link.ResortId,
                resort => resort.Id,
                (link, resort) => new SearchResortRow(link.SearchMatrixId, resort.Id, resort.Code, resort.GatewayAirportId)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var online = await _context
            .ResortSpans
            .AsNoTracking()
            .Where(span => span.EndDate == ResortSpan.OpenEnd && span.Status == ResortSpanStatus.Online)
            .Select(span => span.ResortId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var airports = await _context
            .SearchDepartureAirports
            .AsNoTracking()
            .Join
            (
                _context.Airports,
                link => link.AirportId,
                airport => airport.Id,
                (link, airport) => new SearchAirportRow(link.SearchMatrixId, airport.Id, airport.Code)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var resortsBySearch = resorts.ToLookup(row => row.SearchId);
        var airportsBySearch = airports.ToLookup(row => row.SearchId);
        var onlineIds = online.ToHashSet();

        return searches
            .OrderBy(search => search.CreatedUtc)
            .ThenBy(search => search.Id)
            .Select(search => ActiveSearchOf(search, resortsBySearch[search.Id], airportsBySearch[search.Id], onlineIds))
            .ToList();
    }



    /// <inheritdoc />
    public async Task<RunState?> ReadLastRunAsync(CancellationToken cancellationToken)
    {
        var last = await _context
            .Runs
            .AsNoTracking()
            .OrderByDescending(run => run.StartedUtc)
            .ThenByDescending(run => run.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (last is null)
        {
            return null;
        }

        var roomLease = await _context
            .SearchRequests
            .Where(request => request.RunId == last.Id)
            .MaxAsync(request => request.LeaseExpiresUtc, cancellationToken)
            .ConfigureAwait(false);

        var flightLease = await _context
            .FlightSets
            .Where(flights => flights.RunId == last.Id)
            .MaxAsync(flights => flights.LeaseExpiresUtc, cancellationToken)
            .ConfigureAwait(false);

        return new RunState(last.Id, last.Status, Later(roomLease, flightLease), last.LastClaimUtc);
    }



    /// <inheritdoc />
    /// <remarks>
    /// The rows are stored by one <c>SaveChanges</c>: all of them or none. A lookup is stored
    /// waiting, and nothing is leased.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// The closure of the earlier run is missing while that run is in progress, or it names another run.
    /// </exception>
    /// <exception cref="InvalidOperationException">The earlier run to close is not in the database.</exception>
    public async Task<Guid> CreateAsync(NewRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (run.EarlierRunClosure is { } named && named.RunId != run.EarlierRunToClose)
        {
            throw new ArgumentException($"The closure names the run {named.RunId}, not the earlier run to close.", nameof(run));
        }

        if (run.EarlierRunToClose is { } earlierId)
        {
            var earlier = await _context
                .Runs
                .SingleOrDefaultAsync(stored => stored.Id == earlierId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException($"The run {earlierId} to close is not in the database.");

            // A run that is finished stays as it is.
            if (earlier.Status == RunStatus.InProgress)
            {
                var closure = run.EarlierRunClosure
                    ?? throw new ArgumentException($"The run {earlierId} is in progress and needs a closure.", nameof(run));

                await EndAsync(earlier, closure, cancellationToken).ConfigureAwait(false);
            }
        }

        var id = Add(run);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return id;
    }



    /// <inheritdoc />
    public async Task<RunStatus?> ReadStatusAsync(Guid runId, CancellationToken cancellationToken)
    {
        var statuses = await _context
            .Runs
            .AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => run.Status)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return statuses.Count == 0 ? null : statuses[0];
    }



    /// <inheritdoc />
    /// <remarks>
    /// Among lookups of the same run order the earliest check-in goes first, then the lower id. The
    /// lease, the new attempt token and the worker's mark on the run are stored by one
    /// <c>SaveChanges</c>; the row version of the lookup makes a second claim of the same row fail,
    /// and the worker that lost claims the next lookup that waits.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The run is not in the database.</exception>
    public Task<ClaimedLookup?> ClaimLookupAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);

        return ClaimAsync(() => ClaimLookupOnceAsync(claim, cancellationToken));
    }



    /// <summary>
    /// Claims again when another worker took the row between the read and the write. The loser of
    /// such a race is given the next row that waits, not the database's exception.
    /// </summary>
    /// <remarks>Internal so the tests can lose the race on purpose.</remarks>
    /// <exception cref="DbUpdateConcurrencyException">The claim was lost <see cref="MaxClaimTries"/> times in a row.</exception>
    internal async Task<T?> ClaimAsync<T>(Func<Task<T?>> claimOnce)
        where T : class
    {
        var tries = 0;

        while (true)
        {
            tries++;

            try
            {
                return await claimOnce().ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException) when (tries < MaxClaimTries)
            {
                // What was read is out of date; the next try reads it again.
                _context.ChangeTracker.Clear();
            }
        }
    }



    private async Task<ClaimedLookup?> ClaimLookupOnceAsync(WorkClaim claim, CancellationToken cancellationToken)
    {

        var run = await _context
            .Runs
            .SingleOrDefaultAsync(stored => stored.Id == claim.RunId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The run {claim.RunId} is not in the database.");

        var next = await _context
            .SearchRequests
            .Where(request => request.RunId == claim.RunId && request.Status == WorkStatus.Pending)
            .Where(request => request.LeaseExpiresUtc == null || request.LeaseExpiresUtc <= claim.NowUtc)
            .OrderByDescending(request => request.RunOrder)
            .ThenBy(request => request.CheckIn)
            .ThenBy(request => request.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (next is null)
        {
            return null;
        }

        var resortCode = await _context
            .Resorts
            .Where(resort => resort.Id == next.ResortId)
            .Select(resort => resort.Code)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);

        var attempt = Lease(run, next, claim);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ClaimedLookup
        (
            next.Id,
            attempt,
            claim.LeaseExpiresUtc,
            resortCode,
            next.CheckIn,
            next.CheckOut,
            next.AdultCount,
            next.ChildCount,
            next.InfantCount
        );
    }



    /// <inheritdoc />
    /// <remarks>
    /// The earliest departure goes first, then the lower id. The resort that is named is the one
    /// with the lowest code among the resorts the flight set serves in this run.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The run is not in the database, or the flight set serves no room lookup.
    /// </exception>
    public Task<ClaimedFlightSet?> ClaimFlightSetAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);

        return ClaimAsync(() => ClaimFlightSetOnceAsync(claim, cancellationToken));
    }



    private async Task<ClaimedFlightSet?> ClaimFlightSetOnceAsync(WorkClaim claim, CancellationToken cancellationToken)
    {

        var run = await _context
            .Runs
            .SingleOrDefaultAsync(stored => stored.Id == claim.RunId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The run {claim.RunId} is not in the database.");

        var next = await _context
            .FlightSets
            .Where(flights => flights.RunId == claim.RunId && flights.Status == WorkStatus.Pending)
            .Where(flights => flights.LeaseExpiresUtc == null || flights.LeaseExpiresUtc <= claim.NowUtc)
            .OrderBy(flights => flights.DepartDate)
            .ThenBy(flights => flights.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (next is null)
        {
            return null;
        }

        var airportCodes = await _context
            .Airports
            .Where(airport => airport.Id == next.OriginAirportId || airport.Id == next.GatewayAirportId)
            .ToDictionaryAsync(airport => airport.Id, airport => airport.Code, cancellationToken)
            .ConfigureAwait(false);
        var served = await RoomLookupServedByAsync(next.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The flight set {next.Id} serves no room lookup.");
        var attempt = Lease(run, next, claim);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ClaimedFlightSet
        (
            next.Id,
            attempt,
            claim.LeaseExpiresUtc,
            served.ResortCode,
            airportCodes[next.OriginAirportId],
            airportCodes[next.GatewayAirportId],
            next.DepartDate,
            next.ReturnDate,
            next.Cabin,
            next.AdultCount,
            next.ChildCount,
            next.InfantCount
        );
    }



    /// <summary>
    /// The room lookup a flight set is looked up through: the one of the resort with the lowest code
    /// among the resorts the flight set serves in this run. The site shows flights only after a room
    /// is chosen, so the worker is told that resort, and the totals it reads include one of that
    /// resort's rooms. It is <see langword="null"/> when the flight set serves no room lookup.
    /// </summary>
    private async Task<ServedLookup?> RoomLookupServedByAsync(Guid flightSetId, CancellationToken cancellationToken)
    {
        var served = await _context
            .SearchItemFlightSets
            .Where(link => link.FlightSetId == flightSetId)
            .Join(_context.SearchItems, link => link.SearchItemId, item => item.Id, (_, item) => item.SearchRequestId)
            .Join(_context.SearchRequests, requestId => requestId, request => request.Id, (_, request) => request)
            .Join
            (
                _context.Resorts,
                request => request.ResortId,
                resort => resort.Id,
                (request, resort) => new ServedLookup(resort.Code, request.Id)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return served
            .OrderBy(lookup => lookup.ResortCode, StringComparer.Ordinal)
            .ThenBy(lookup => lookup.RequestId)
            .FirstOrDefault();
    }



    /// <summary>
    /// The price of each room the flight set's totals can include, by category code: the rooms of
    /// the lookup the flight set is looked up through that have a price. A room that is sold out
    /// has none.
    /// </summary>
    private async Task<Dictionary<string, decimal>> RoomPricesOfAsync(Guid flightSetId, CancellationToken cancellationToken)
    {
        var served = await RoomLookupServedByAsync(flightSetId, cancellationToken).ConfigureAwait(false);

        if (served is null)
        {
            return new Dictionary<string, decimal>(StringComparer.Ordinal);
        }

        var rooms = await _context
            .RoomResults
            .Where(room => room.SearchRequestId == served.RequestId && room.TotalAmount != null)
            .Join
            (
                _context.RoomCategories,
                room => room.RoomCategoryId,
                category => category.Id,
                (room, category) => new { category.Code, Amount = room.TotalAmount!.Value }
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rooms
            .GroupBy(room => room.Code, StringComparer.Ordinal)
            .ToDictionary(room => room.Key, room => room.Min(price => price.Amount), StringComparer.Ordinal);
    }



    /// <summary>A room lookup a flight set serves, with the code of its resort.</summary>
    private sealed record ServedLookup(string ResortCode, Guid RequestId);



    /// <inheritdoc />
    public async Task<RunWork> ReadWorkAsync(Guid runId, CancellationToken cancellationToken)
    {
        var parts = await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.RunId == runId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var requests = await _context
            .SearchRequests
            .AsNoTracking()
            .Where(request => request.RunId == runId)
            .ToDictionaryAsync(request => request.Id, request => request.Status, cancellationToken)
            .ConfigureAwait(false);
        var flightSets = await _context
            .FlightSets
            .AsNoTracking()
            .Where(flights => flights.RunId == runId)
            .ToDictionaryAsync(flights => flights.Id, flights => flights.Status, cancellationToken)
            .ConfigureAwait(false);
        var partIds = parts
            .Select(part => part.Id)
            .ToList();
        var items = await _context
            .SearchItems
            .AsNoTracking()
            .Where(item => partIds.Contains(item.MatrixRunId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var itemIds = items
            .Select(item => item.Id)
            .ToList();
        var links = await _context
            .SearchItemFlightSets
            .AsNoTracking()
            .Where(link => itemIds.Contains(link.SearchItemId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var searchOfPart = parts.ToDictionary(part => part.Id, part => part.SearchMatrixId);
        var searchOfItem = items.ToDictionary(item => item.Id, item => searchOfPart[item.MatrixRunId]);
        var rooms = items.Select(item => new SearchWork(searchOfItem[item.Id], requests[item.SearchRequestId]));
        var flights = links.Select(link => new SearchWork(searchOfItem[link.SearchItemId], flightSets[link.FlightSetId]));

        return new RunWork
        (
            SearchIdsOf(parts, isSkipped: false),
            SearchIdsOf(parts, isSkipped: true),
            [.. requests.Values, .. flightSets.Values],
            [.. rooms, .. flights]
        );
    }



    private static List<Guid> SearchIdsOf(List<MatrixRun> parts, bool isSkipped)
    {
        return parts
            .Where(part => part.SkipReason is not null == isSkipped)
            .Select(part => part.SearchMatrixId)
            .Order()
            .ToList();
    }



    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The run is not in the database.</exception>
    public async Task CloseAsync(RunClosure closure, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(closure);

        var run = await _context
            .Runs
            .SingleOrDefaultAsync(stored => stored.Id == closure.RunId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The run {closure.RunId} is not in the database.");

        await EndAsync(run, closure, cancellationToken).ConfigureAwait(false);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// Ends a run as the closure says: its status, the outcome of each of its searches, and every
    /// lease still held in it given back. Nothing is saved: the caller saves it with the rest of
    /// its change.
    /// </summary>
    private async Task EndAsync
    (
        Run run,
        RunClosure closure,
        CancellationToken cancellationToken
    )
    {
        var parts = await _context
            .MatrixRuns
            .Where(part => part.RunId == run.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var leasedRequests = await _context
            .SearchRequests
            .Where(request => request.RunId == run.Id && request.LeaseExpiresUtc != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var leasedFlightSets = await _context
            .FlightSets
            .Where(flights => flights.RunId == run.Id && flights.LeaseExpiresUtc != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        End(run, parts, closure);
        Release(leasedRequests, leasedFlightSets);
    }



    private static void End(Run run, List<MatrixRun> parts, RunClosure closure)
    {
        run.Status = closure.Status;
        run.FinishedUtc = closure.FinishedUtc;
        run.AbortReason = closure.AbortReason;
        run.AbortKind = closure.AbortKind;

        foreach (var part in parts)
        {
            part.Outcome = closure.Outcomes[part.SearchMatrixId];
        }
    }



    /// <inheritdoc />
    /// <remarks>
    /// The time the run had worked before this resume is added up: from its start, or its last
    /// resume, to the instant it ended. For a run that never ended (its worker crashed) the last
    /// claim stands in for the end.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The run is not in the database.</exception>
    public async Task ReopenAsync
    (
        Guid runId,
        DateTimeOffset resumedUtc,
        CancellationToken cancellationToken
    )
    {
        var run = await _context
            .Runs
            .SingleOrDefaultAsync(stored => stored.Id == runId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The run {runId} is not in the database.");
        var parts = await _context
            .MatrixRuns
            .Where(part => part.RunId == runId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var requests = await _context
            .SearchRequests
            .Where(request => request.RunId == runId)
            .Where(request => request.Status == WorkStatus.Failed || request.LeaseExpiresUtc != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var flightSets = await _context
            .FlightSets
            .Where(flights => flights.RunId == runId)
            .Where(flights => flights.Status == WorkStatus.Failed || flights.LeaseExpiresUtc != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Reopen(run, parts, resumedUtc);
        Requeue(requests, flightSets);
        Release(requests, flightSets);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    private static void Reopen(Run run, List<MatrixRun> parts, DateTimeOffset resumedUtc)
    {
        var stretchStart = run.ResumedUtc ?? run.StartedUtc;
        var stretchEnd = run.FinishedUtc ?? run.LastClaimUtc ?? stretchStart;

        run.WorkedSecondsBeforeResume += Math.Max(0, (int)(stretchEnd - stretchStart).TotalSeconds);
        run.Status = RunStatus.InProgress;
        run.FinishedUtc = null;
        run.AbortReason = null;
        run.AbortKind = null;
        run.ResumedUtc = resumedUtc;

        foreach (var part in parts)
        {
            part.Outcome = RunStatus.InProgress;
        }
    }



    /// <summary>
    /// Makes the work that failed wait again. The error it last reported stays on the row.
    /// </summary>
    private static void Requeue(List<SearchRequest> requests, List<FlightSet> flightSets)
    {
        foreach (var request in requests.Where(request => request.Status == WorkStatus.Failed))
        {
            request.Status = WorkStatus.Pending;
        }

        foreach (var flights in flightSets.Where(flights => flights.Status == WorkStatus.Failed))
        {
            flights.Status = WorkStatus.Pending;
        }
    }



    /// <inheritdoc />
    public Task<WorkAttempt?> ReadLookupAttemptAsync
    (
        Guid runId,
        Guid requestId,
        CancellationToken cancellationToken
    )
    {
        return _context
            .SearchRequests
            .AsNoTracking()
            .Where(request => request.Id == requestId && request.RunId == runId)
            .Select(request => new WorkAttempt(request.Attempt, request.LeaseExpiresUtc, request.ResultSha256))
            .FirstOrDefaultAsync(cancellationToken);
    }



    /// <inheritdoc />
    /// <remarks>
    /// A room category is found by the resort and its code, a vocabulary value by its vocabulary
    /// and its text; one that is not known yet is added, and one that is known is marked as seen
    /// again. Everything is stored by one <c>SaveChanges</c>. When the scraper skipped cards for a
    /// price above $99,999.99, each Admin gets an Open issue about the run (Barefoot#916).
    /// </remarks>
    /// <exception cref="InvalidOperationException">The run has no such room lookup.</exception>
    public async Task<bool> StoreRoomsAsync(RoomsToStore rooms, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rooms);

        var request = await _context
            .SearchRequests
            .SingleOrDefaultAsync(stored => stored.Id == rooms.RequestId && stored.RunId == rooms.RunId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The run {rooms.RunId} has no room lookup {rooms.RequestId}.");

        if (request.Attempt != rooms.Attempt || request.ResultSha256 is not null)
        {
            return false;
        }

        await new RoomResultWriter(_context)
            .WriteAsync(request, rooms.Rooms, rooms.CapturedUtc, cancellationToken)
            .ConfigureAwait(false);

        Settle(request, rooms);

        var isStored = await SaveUnlessOvertakenAsync
            (
                async () => await ReadLookupAttemptAsync(rooms.RunId, rooms.RequestId, cancellationToken).ConfigureAwait(false),
                rooms.Attempt,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (isStored && rooms.SkippedPrices.Count > 0)
        {
            await RaiseOverCapAsync(rooms.RunId, "room", rooms.SkippedPrices, rooms.CapturedUtc, cancellationToken).ConfigureAwait(false);
        }

        return isStored;
    }



    /// <summary>
    /// Tells each Admin that the run's scraper skipped cards for a price above $99,999.99. The rest
    /// of the lookup is already stored: the issue only asks for the skipped cards to be looked into.
    /// </summary>
    private Task<int> RaiseOverCapAsync
    (
        Guid runId,
        string what,
        IReadOnlyList<SkippedPrice> skipped,
        DateTimeOffset capturedUtc,
        CancellationToken cancellationToken
    )
    {
        var issue = PriceOverCapIssue.Of(runId, what, skipped, capturedUtc);

        return new IssueStore(_context).RaiseForAdminsAsync(issue, cancellationToken);
    }



    /// <summary>
    /// Saves a result. The row of the work was read with its version, so a result or a claim that
    /// was stored since makes this save fail; so does a row both writers add, such as a room
    /// category neither had seen. Nothing of this save is kept then.
    /// </summary>
    /// <param name="readAttempt">Reads what the row of the work says now.</param>
    /// <param name="attempt">The attempt the result is of.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns><see langword="false"/> when the row changed since it was read.</returns>
    /// <exception cref="DbUpdateException">The save failed and the row did not change: it failed for another reason.</exception>
    private async Task<bool> SaveUnlessOvertakenAsync
    (
        Func<Task<WorkAttempt?>> readAttempt,
        Guid attempt,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            _context.ChangeTracker.Clear();

            var now = await readAttempt().ConfigureAwait(false);

            if (now is not null && now.Attempt == attempt && now.ResultSha256 is null)
            {
                throw;
            }

            return false;
        }

        return true;
    }



    /// <inheritdoc />
    public Task<WorkAttempt?> ReadFlightSetAttemptAsync
    (
        Guid runId,
        Guid flightSetId,
        CancellationToken cancellationToken
    )
    {
        return _context
            .FlightSets
            .AsNoTracking()
            .Where(flights => flights.Id == flightSetId && flights.RunId == runId)
            .Select(flights => new WorkAttempt(flights.Attempt, flights.LeaseExpiresUtc, flights.ResultSha256))
            .FirstOrDefaultAsync(cancellationToken);
    }



    /// <inheritdoc />
    /// <remarks>
    /// A round trip is stored as one option with a way out and a way back; the legs of each keep
    /// their order, counted from 1. Its airfare is the total on the card less the price of the room
    /// the total includes (DESIGN §6): the room with that category code at the resort the claim
    /// named. A round trip whose room has no price there is not stored: a room without a price is
    /// not available, and there is no airfare for a stay that cannot be booked. Everything is
    /// stored by one <c>SaveChanges</c>. An airfare below zero, a total less than the room alone, is
    /// stored as it is, and each Admin gets an Open issue about the run (Barefoot#897); so do round
    /// trips the scraper skipped for a total above $99,999.99 (Barefoot#916).
    /// </remarks>
    /// <exception cref="InvalidOperationException">The run has no such flight set.</exception>
    public async Task<bool> StoreFlightsAsync(FlightsToStore flights, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(flights);

        var flightSet = await _context
            .FlightSets
            .SingleOrDefaultAsync(stored => stored.Id == flights.FlightSetId && stored.RunId == flights.RunId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The run {flights.RunId} has no flight set {flights.FlightSetId}.");

        if (flightSet.Attempt != flights.Attempt || flightSet.ResultSha256 is not null)
        {
            return false;
        }

        var roomPrices = await RoomPricesOfAsync(flightSet.Id, cancellationToken).ConfigureAwait(false);
        var belowZero = new List<(ScrapedItinerary Option, decimal RoomAmount)>();

        foreach (var option in flights.Options)
        {
            if (roomPrices.TryGetValue(option.RoomCategoryCode.Trim(), out var roomAmount))
            {
                AddOption(flightSet.Id, option, roomAmount);

                if (option.TotalAmount < roomAmount)
                {
                    belowZero.Add((option, roomAmount));
                }
            }
        }

        flightSet.Status = flights.Status;
        flightSet.ResultSha256 = flights.ResultSha256;
        flightSet.CapturedUtc = flights.CapturedUtc;
        flightSet.LastError = flights.Note;
        flightSet.LeasedBy = null;
        flightSet.LeaseExpiresUtc = null;

        var isStored = await SaveUnlessOvertakenAsync
            (
                async () => await ReadFlightSetAttemptAsync(flights.RunId, flights.FlightSetId, cancellationToken).ConfigureAwait(false),
                flights.Attempt,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (isStored && belowZero.Count > 0)
        {
            await RaiseBelowZeroAsync(flights, belowZero, cancellationToken).ConfigureAwait(false);
        }

        if (isStored && flights.SkippedPrices.Count > 0)
        {
            await RaiseOverCapAsync(flights.RunId, "flight", flights.SkippedPrices, flights.CapturedUtc, cancellationToken).ConfigureAwait(false);
        }

        return isStored;
    }



    /// <summary>
    /// Tells each Admin that the run stored airfares below zero, naming the lowest of them. The
    /// round trips are already stored: the issue only asks for them to be looked into.
    /// </summary>
    private Task<int> RaiseBelowZeroAsync
    (
        FlightsToStore flights,
        List<(ScrapedItinerary Option, decimal RoomAmount)> belowZero,
        CancellationToken cancellationToken
    )
    {
        var lowest = belowZero
            .OrderBy(pair => pair.Option.TotalAmount - pair.RoomAmount)
            .First();
        var issue = NegativeFareIssue.Of
        (
            flights.RunId,
            lowest.Option.RoomCategoryCode,
            lowest.Option.TotalAmount,
            lowest.RoomAmount,
            belowZero.Count,
            flights.CapturedUtc
        );

        return new IssueStore(_context).RaiseForAdminsAsync(issue, cancellationToken);
    }



    private void AddOption(Guid flightSetId, ScrapedItinerary itinerary, decimal roomAmount)
    {
        var optionId = Guid.NewGuid();

        _context.FlightOptions.Add
        (
            new FlightOption
            {
                Id = optionId,
                FlightSetId = flightSetId,
                FareAmount = itinerary.TotalAmount - roomAmount,
            }
        );

        AddDirection(optionId, itinerary.Outbound, isReturn: false);
        AddDirection(optionId, itinerary.Return, isReturn: true);
    }



    private void AddDirection(Guid optionId, ScrapedDirection direction, bool isReturn)
    {
        var directionId = Guid.NewGuid();

        _context.FlightDirections.Add
        (
            new FlightDirection
            {
                Id = directionId,
                FlightOptionId = optionId,
                IsReturn = isReturn,
                IsOvernight = direction.IsOvernight,
            }
        );
        _context.FlightLegs.AddRange
        (
            direction
                .Legs
                .Select
                (
                    (leg, index) => new FlightLeg
                    {
                        Id = Guid.NewGuid(),
                        FlightDirectionId = directionId,
                        Sequence = index + 1,
                        Carrier = leg.Carrier,
                        FlightNumber = leg.FlightNumber,
                        OperatingCarrier = leg.OperatingCarrier,
                        CabinName = leg.CabinName,
                        FareCode = leg.FareCode,
                        DepartureDate = leg.DepartureDate,
                        DepartureTime = leg.DepartureTime,
                        DepartureAirportCode = leg.DepartureAirportCode,
                        ArrivalTime = leg.ArrivalTime,
                        ArrivalAirportCode = leg.ArrivalAirportCode,
                        IsOvernight = leg.IsOvernight,
                    }
                )
        );
    }



    /// <summary>
    /// Marks a room lookup as answered: where it stands, what was reported, and no lease.
    /// </summary>
    private static void Settle(SearchRequest request, RoomsToStore rooms)
    {
        request.Status = rooms.Status;
        request.ResultSha256 = rooms.ResultSha256;
        request.CapturedUtc = rooms.CapturedUtc;
        request.LastError = rooms.Note;
        request.LeasedBy = null;
        request.LeaseExpiresUtc = null;
    }



    /// <summary>
    /// Gives back every lease, so that a run that has ended never looks as if a worker were on it.
    /// </summary>
    private static void Release(List<SearchRequest> requests, List<FlightSet> flightSets)
    {
        foreach (var request in requests)
        {
            request.LeasedBy = null;
            request.LeaseExpiresUtc = null;
        }

        foreach (var flights in flightSets)
        {
            flights.LeasedBy = null;
            flights.LeaseExpiresUtc = null;
        }
    }



    /// <summary>
    /// Hands a flight set to a worker: a new attempt token, a lease, and the worker's mark on the
    /// run. A result stored for an earlier attempt no longer answers a repeat.
    /// </summary>
    private static Guid Lease(Run run, FlightSet flights, WorkClaim claim)
    {
        var attempt = Guid.NewGuid();

        flights.Attempt = attempt;
        flights.LeasedBy = claim.Worker;
        flights.LeaseExpiresUtc = claim.LeaseExpiresUtc;
        flights.ResultSha256 = null;

        run.WorkerName = claim.Worker;
        run.LastClaimUtc = claim.NowUtc;

        return attempt;
    }



    /// <summary>
    /// Hands a lookup to a worker: a new attempt token, a lease, and the worker's mark on the run.
    /// A result stored for an earlier attempt no longer answers a repeat.
    /// </summary>
    private static Guid Lease(Run run, SearchRequest request, WorkClaim claim)
    {
        var attempt = Guid.NewGuid();

        request.Attempt = attempt;
        request.AttemptCount++;
        request.LeasedBy = claim.Worker;
        request.LeaseExpiresUtc = claim.LeaseExpiresUtc;
        request.ResultSha256 = null;

        run.WorkerName = claim.Worker;
        run.LastClaimUtc = claim.NowUtc;

        return attempt;
    }



    private Guid Add(NewRun run)
    {
        var runId = Guid.NewGuid();

        _context.Runs.Add
        (
            new Run
            {
                Id = runId,
                Trigger = run.Trigger,
                Status = RunStatus.InProgress,
                StartedUtc = run.StartedUtc,
            }
        );

        var matrixRuns = run
            .Searches
            .Select(search => MatrixRunOf(runId, search))
            .ToList();
        var requests = run
            .Expansion
            .Requests
            .Select(request => RequestOf(runId, request))
            .ToList();
        var flightSets = run
            .Expansion
            .FlightSets
            .Select(key => (Key: key, Row: FlightSetOf(runId, key)))
            .ToList();

        _context.MatrixRuns.AddRange(matrixRuns);
        _context.SearchRequests.AddRange(requests.Select(request => request.Row));
        _context.FlightSets.AddRange(flightSets.Select(flights => flights.Row));

        AddItems
        (
            run.Expansion.Items,
            matrixRuns
                .Where(matrixRun => matrixRun.SkipReason is null)
                .ToDictionary(matrixRun => matrixRun.SearchMatrixId, matrixRun => matrixRun.Id),
            requests.ToDictionary(request => request.Key, request => request.Row.Id),
            flightSets.ToDictionary(flights => flights.Key, flights => flights.Row.Id)
        );

        return runId;
    }



    private void AddItems
    (
        IReadOnlyList<PlannedItem> items,
        Dictionary<Guid, Guid> matrixRunIds,
        Dictionary<LookupKey, Guid> requestIds,
        Dictionary<FlightSetKey, Guid> flightSetIds
    )
    {
        foreach (var item in items)
        {
            var itemId = Guid.NewGuid();

            _context.SearchItems.Add
            (
                new SearchItem
                {
                    Id = itemId,
                    MatrixRunId = matrixRunIds[item.SearchId],
                    SearchRequestId = requestIds[item.Request],
                    Cabin = item.Cabin,
                }
            );
            _context.SearchItemFlightSets.AddRange
            (
                item
                    .FlightSets
                    .Select
                    (
                        key => new SearchItemFlightSet
                        {
                            Id = Guid.NewGuid(),
                            SearchItemId = itemId,
                            FlightSetId = flightSetIds[key],
                        }
                    )
            );
        }
    }



    private static MatrixRun MatrixRunOf(Guid runId, NewRunSearch search)
    {
        return new MatrixRun
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            SearchMatrixId = search.SearchId,
            FirstCheckIn = search.FirstCheckIn,
            LastCheckIn = search.LastCheckIn,
            Stage = SearchRunStage.Exploded,
            Outcome = RunStatus.InProgress,
            SkipReason = search.SkipReason,
        };
    }



    private static (LookupKey Key, SearchRequest Row) RequestOf(Guid runId, PlannedRequest request)
    {
        var row = new SearchRequest
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            ResortId = request.Key.ResortId,
            CheckIn = request.Key.CheckIn,
            CheckOut = request.Key.CheckOut,
            AdultCount = request.Key.AdultCount,
            ChildCount = request.Key.ChildCount,
            InfantCount = request.Key.InfantCount,
            RunOrder = request.RunOrder,
            Status = WorkStatus.Pending,
        };

        return (request.Key, row);
    }



    private static FlightSet FlightSetOf(Guid runId, FlightSetKey key)
    {
        return new FlightSet
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            OriginAirportId = key.OriginAirportId,
            GatewayAirportId = key.GatewayAirportId,
            DepartDate = key.Depart,
            ReturnDate = key.Return,
            Cabin = key.Cabin,
            AdultCount = key.AdultCount,
            ChildCount = key.ChildCount,
            InfantCount = key.InfantCount,
            Status = WorkStatus.Pending,
        };
    }



    private static DateTimeOffset? Later(DateTimeOffset? left, DateTimeOffset? right)
    {
        if (left is null)
        {
            return right;
        }

        return right > left ? right : left;
    }



    private static ActiveSearch ActiveSearchOf
    (
        SearchMatrix search,
        IEnumerable<SearchResortRow> resorts,
        IEnumerable<SearchAirportRow> airports,
        HashSet<Guid> online
    )
    {
        return new ActiveSearch
        {
            SearchId = search.Id,
            Resorts = resorts
                .OrderBy(row => row.Code, StringComparer.Ordinal)
                .Select(row => new ActiveSearchResort(row.ResortId, row.GatewayAirportId, online.Contains(row.ResortId)))
                .ToList(),
            Window = WindowOf(search),
            NightCount = search.NightCount,
            AdultCount = search.AdultCount,
            ChildCount = search.ChildCount,
            InfantCount = search.InfantCount,
            RunOrder = search.RunOrder,
            Cabin = search.IncludeFlights ? search.Cabin : null,
            DepartureAirportIds = search.IncludeFlights
                ? airports
                    .OrderBy(row => row.Code, StringComparer.Ordinal)
                    .Select(row => row.AirportId)
                    .ToList()
                : [],
        };
    }



    private static CheckInWindow WindowOf(SearchMatrix search)
    {
        return search switch
        {
            {
                WindowKind: WindowKind.Recurring,
                RecurringFirstMonth: { } firstMonth,
                RecurringFirstDay: { } firstDay,
                RecurringLastMonth: { } lastMonth,
                RecurringLastDay: { } lastDay,
            } => new RecurringWindow(new MonthDay(firstMonth, firstDay), new MonthDay(lastMonth, lastDay)),
            {
                WindowKind: WindowKind.OneTime,
                FirstCheckIn: { } first,
                LastCheckIn: { } last,
            } => new OneTimeWindow(first, last),
            _ => throw new InvalidOperationException($"The active search {search.Id} has no usable check-in window."),
        };
    }



    private sealed record SearchResortRow
    (
        Guid SearchId,
        Guid ResortId,
        string Code,
        Guid? GatewayAirportId
    );



    private sealed record SearchAirportRow(Guid SearchId, Guid AirportId, string Code);
}
