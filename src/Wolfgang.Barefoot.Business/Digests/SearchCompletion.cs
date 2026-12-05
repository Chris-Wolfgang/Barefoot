using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Completes a search for a run (DESIGN §9; ADR 0006 §1): builds the search's digest from what the
/// run found and stores it, one delivery per recipient, waiting to be sent. Nothing is sent here.
/// </summary>
public sealed class SearchCompletion
{
    private readonly IDigestSource _source;

    private readonly IDigestStore _store;

    private readonly IDigestLinks _links;

    private readonly DigestLayout _layout;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="source">What runs found.</param>
    /// <param name="store">The stored digests.</param>
    /// <param name="links">The links into the web UI.</param>
    /// <param name="layout">What every digest has in common.</param>
    /// <param name="clock">The clock.</param>
    public SearchCompletion
    (
        IDigestSource source,
        IDigestStore store,
        IDigestLinks links,
        DigestLayout layout,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(clock);

        _source = source;
        _store = store;
        _links = links;
        _layout = layout;
        _clock = clock;
    }



    /// <summary>
    /// Builds and stores the digest of a search for a run, and says how the run went for the
    /// search. A repeat stores no second digest (ADR 0012 §4). A search the run left out gets no
    /// digest.
    /// </summary>
    /// <remarks>
    /// The answer is worked out each time from where the lookups stand, so it is the same on a
    /// repeat only while they do not change. After a resume that redid failed lookups it can say
    /// Complete while the one digest the search has still says what the run had found before the
    /// resume: a resumed run gives no new digest. Whether it should is not decided (ADR 0019 leaves
    /// the digests of a resumed run open; Barefoot#426).
    /// </remarks>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search whose work is done.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.SearchNotFound"/>: the search is not part of the run.
    /// <see cref="RunErrors.SearchNotSettled"/>: lookups of the search still wait, and it has no digest yet.
    /// </exception>
    public async Task<SearchRunResponse> CompleteAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var stage = await _store.ReadStageAsync(runId, searchId, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.SearchNotFound, searchId, runId);

        var progress = await _source.ReadProgressAsync(runId, searchId, cancellationToken).ConfigureAwait(false);
        var answer = new SearchRunResponse(searchId, OutcomeOf(progress));

        if (stage >= SearchRunStage.Aggregated)
        {
            return answer;
        }

        // A digest is made once and then kept, so it is made only of settled work. One made while
        // lookups still wait would say less than the run found, for good.
        if (progress.WaitingCount > 0)
        {
            throw new ErrorCodeException(RunErrors.SearchNotSettled, searchId, progress.WaitingCount);
        }

        var search = await _source.ReadSearchAsync(runId, searchId, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.SearchNotFound, searchId, runId);

        if (search.SkipReason is not null)
        {
            return answer;
        }

        var parts = new DigestParts
        {
            RunId = runId,
            Search = search,
            Found = await ReadFoundAsync(runId, searchId, cancellationToken).ConfigureAwait(false),
            Previous = await ReadPreviousAsync(runId, searchId, cancellationToken).ConfigureAwait(false),
            Progress = progress,
            SearchedOn = DigestDate.Of(search.RunStartedUtc, search.OwnerTimeZoneId),
        };

        var message = DigestRenderer.Render(DigestAssembly.Of(parts, _layout, _links));

        var digest = new DigestToStore
        {
            RunId = runId,
            SearchId = searchId,
            CreatedUtc = _clock.GetUtcNow(),
            Subject = message.Subject,
            HtmlBody = message.HtmlBody,
            TextBody = message.TextBody,
            Addresses = DigestRecipients
                .Of(search.OwnerId, search.OwnerAddress, search.ExtraAddresses)
                .Select(addressee => new DigestAddress(addressee.UserId, addressee.Address))
                .ToList(),
        };

        await _store.StoreAsync(digest, cancellationToken).ConfigureAwait(false);

        return answer;
    }



    /// <summary>
    /// How the run went for a search: every lookup done, some, or none.
    /// </summary>
    private static RunStatus OutcomeOf(DigestProgress progress)
    {
        var doneCount = progress.RoomsDoneCount + progress.FlightsDoneCount;

        if (doneCount == 0)
        {
            return RunStatus.Failed;
        }

        return doneCount < progress.RoomsCount + progress.FlightsCount
            ? RunStatus.Incomplete
            : RunStatus.Complete;
    }



    private async Task<DigestFound> ReadFoundAsync(Guid runId, Guid searchId, CancellationToken cancellationToken)
    {
        var rooms = await _source.ReadRoomsAsync(runId, searchId, cancellationToken).ConfigureAwait(false);
        var fares = await _source.ReadFaresAsync(runId, searchId, cancellationToken).ConfigureAwait(false);

        return new DigestFound(rooms, fares);
    }



    /// <summary>
    /// What the run before found, or <see langword="null"/> when no earlier run gave the search a
    /// digest.
    /// </summary>
    private async Task<DigestFound?> ReadPreviousAsync(Guid runId, Guid searchId, CancellationToken cancellationToken)
    {
        var previousRunId = await _source.ReadPreviousRunAsync(runId, searchId, cancellationToken).ConfigureAwait(false);

        return previousRunId is { } before
            ? await ReadFoundAsync(before, searchId, cancellationToken).ConfigureAwait(false)
            : null;
    }
}
