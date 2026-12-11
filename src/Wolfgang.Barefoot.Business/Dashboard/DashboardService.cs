using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Business.Dashboard;

/// <summary>
/// Reads the caller's Dashboard (DESIGN §12) from their own searches and the digests sent to them.
/// What a run found is read as the Results screen reads it (<see cref="SearchRunResults"/>), so the
/// cheapest total and its change are the ones the Results screen and the digest show.
/// </summary>
public sealed class DashboardService : IDashboardService
{
    /// <summary>How many runs the Recent results list covers.</summary>
    internal const int RecentRunCount = 10;



    /// <summary>The most rooms the Biggest movers list holds.</summary>
    internal const int MoverCount = 5;



    private readonly IDashboardStore _store;

    private readonly SearchRunResults _results;

    private readonly ICaller _caller;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">Reads what the Dashboard is built from.</param>
    /// <param name="results">Finds a search's part of a run.</param>
    /// <param name="source">Reads what a run found for a search.</param>
    /// <param name="caller">Who the work is done for.</param>
    public DashboardService
    (
        IDashboardStore store,
        IResultStore results,
        IDigestSource source,
        ICaller caller
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(caller);

        _store = store;
        // SearchRunResults refuses a missing source under the same parameter name.
        _results = new SearchRunResults(results, source);
        _caller = caller;
    }



    private Guid SignedIn => _caller.PersonId ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);



    /// <inheritdoc />
    /// <remarks>
    /// The next run is not known to the API, so <see cref="DashboardResponse.NextRunUtc"/> is always
    /// <see langword="null"/>. The movers compare the latest finished run the caller's searches were
    /// looked up on with the run before it.
    /// </remarks>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the caller is not a person (no <c>oid</c>).
    /// </exception>
    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        var person = SignedIn;
        var strip = await _store.ReadStripAsync(person, cancellationToken).ConfigureAwait(false);
        var latest = await LatestDigestAsync(person, cancellationToken).ConfigureAwait(false);
        var recent = await _store.ReadRecentAsync(person, runCount: 2, cancellationToken).ConfigureAwait(false);
        var moved = await MoversAsync(person, recent, cancellationToken).ConfigureAwait(false);

        return new DashboardResponse
        (
            strip.ActiveSearchCount,
            strip.LastSearchedUtc,
            NextRunUtc: null,
            strip.LastDigestUtc,
            moved.SinceUtc,
            moved.Movers,
            latest
        );
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the caller is not a person (no <c>oid</c>).
    /// </exception>
    public async Task<IReadOnlyList<RecentResultResponse>> ListRecentResultsAsync(CancellationToken cancellationToken)
    {
        var person = SignedIn;
        var recent = await _store.ReadRecentAsync(person, RecentRunCount, cancellationToken).ConfigureAwait(false);
        var rows = new List<RecentResultResponse>(recent.Count);

        foreach (var facts in recent)
        {
            var summary = facts.SkipReason is null
                ? await SummaryOfAsync(facts.SearchRunId, Visibility.OnlyOf(person), cancellationToken).ConfigureAwait(false)
                : null;

            rows.Add(RecentResults.RowOf(facts, summary));
        }

        return rows;
    }



    private async Task<LatestDigestResponse?> LatestDigestAsync(Guid person, CancellationToken cancellationToken)
    {
        var digest = await _store.ReadLatestDigestAsync(person, cancellationToken).ConfigureAwait(false);

        if (digest is null)
        {
            return null;
        }

        // The digest was sent to the caller, so they see what it reports on whoever owns the search.
        var found = await _results.ReadAsync(digest.SearchRunId, Visibility.EveryOwner, cancellationToken).ConfigureAwait(false);

        if (found is null)
        {
            return null;
        }

        var matches = found
            .Rows
            .Where(row => row.MatchesFilters)
            .ToList();

        return new LatestDigestResponse
        (
            digest.DigestId,
            digest.SearchRunId,
            found.Search.Name,
            digest.SentUtc,
            matches.Count,
            matches.Count == 0 ? null : matches.Min(row => row.TotalAmount),
            matches
                .Select(row => row.ResortId)
                .Distinct()
                .Count()
        );
    }



    private async Task<Moved> MoversAsync
    (
        Guid person,
        IReadOnlyList<SearchRunFacts> recent,
        CancellationToken cancellationToken
    )
    {
        var looked = recent
            .Where(facts => facts.Outcome != RunStatus.InProgress && facts.SkipReason is null)
            .ToList();
        var latest = looked
            .OrderByDescending(facts => facts.RunStartedUtc)
            .Select(facts => (Guid?)facts.RunId)
            .FirstOrDefault();
        var changes = new List<PriceMoverResponse>();
        DateTimeOffset? since = null;

        var parts = looked
            .Where(facts => facts.RunId == latest)
            .Select(facts => facts.SearchRunId);

        foreach (var part in parts)
        {
            var found = await _results.ReadAsync(part, Visibility.OnlyOf(person), cancellationToken).ConfigureAwait(false);

            if (found?.Previous is not { } previous)
            {
                continue;
            }

            since = since is { } known && known > previous.CapturedUtc ? known : previous.CapturedUtc;
            changes.AddRange(MoversOf(part, found.Rows));
        }

        return new Moved(since, PriceMovers.Biggest(changes, MoverCount));
    }



    private static IEnumerable<PriceMoverResponse> MoversOf(Guid searchRunId, IEnumerable<ResultRowResponse> rows)
    {
        return rows
            .Where(row => row.MatchesFilters && row.ChangeAmount is not null)
            .Select
            (
                row => new PriceMoverResponse
                (
                    searchRunId,
                    row.ResortName,
                    row.RoomName,
                    row.CheckIn,
                    row.NightCount,
                    row.ChangeAmount.GetValueOrDefault()
                )
            );
    }



    private async Task<ResultSummaryResponse?> SummaryOfAsync
    (
        Guid searchRunId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var found = await _results.ReadAsync(searchRunId, visibility, cancellationToken).ConfigureAwait(false);

        return found is null
            ? null
            : ResultSummary.Of(found.Rows, found.Previous, offlineResorts: []);
    }



    /// <summary>The movers and the instant of the run they are compared with.</summary>
    private sealed record Moved(DateTimeOffset? SinceUtc, IReadOnlyList<PriceMoverResponse> Movers);
}
