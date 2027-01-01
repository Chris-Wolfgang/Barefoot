using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// What a run does about the searches it could not run in full (DESIGN §4): a search whose
/// one-time window has passed is taken out of the runs and its owner is told; the owner of a
/// search with a resort the booking site does not list is told that the resort is skipped, until
/// a later run finds the resort listed again. The owner of a search whose window passed is told
/// until the search is activated with a window that has not passed (<see cref="Searches.SearchLifecycle"/>),
/// or, as a backstop, until it runs again.
/// </summary>
public sealed class RunNotices
{
    private readonly IRunNoticeStore _store;

    private readonly IIssueStore _issues;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The names of searches and resorts, and the searches to deactivate.</param>
    /// <param name="issues">Where open issues are raised.</param>
    public RunNotices(IRunNoticeStore store, IIssueStore issues)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(issues);

        _store = store;
        _issues = issues;
    }



    /// <summary>
    /// Raises the open issues of a plan and deactivates the searches whose window has passed. An
    /// issue that is already open is not raised again, so the call is safe on every run.
    /// </summary>
    /// <param name="searches">The active searches the plan was made from.</param>
    /// <param name="plan">The plan of the run.</param>
    /// <param name="now">The instant of the run's start.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task TellOwnersAsync
    (
        IReadOnlyList<ActiveSearch> searches,
        RunPlan plan,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(searches);
        ArgumentNullException.ThrowIfNull(plan);

        await ResolveOnlineAsync(searches, now, cancellationToken).ConfigureAwait(false);

        var passed = plan
            .Skipped
            .Where(search => search.Kind == SkipKind.WindowPassed)
            .Select(search => search.SearchId)
            .ToList();
        var passedIds = passed.ToHashSet();

        await ResolveWindowsAsync(searches, passedIds, now, cancellationToken).ConfigureAwait(false);

        var offline = searches
            .Where(search => !passedIds.Contains(search.SearchId))
            .SelectMany(search => search.Resorts.Where(resort => !resort.IsOnline).Select(resort => (search.SearchId, resort.ResortId)))
            .ToList();

        if (passed.Count == 0 && offline.Count == 0)
        {
            return;
        }

        var facts = await _store
            .ReadFactsAsync
            (
                [.. passed, .. offline.Select(pair => pair.SearchId).Distinct()],
                offline.Select(pair => pair.ResortId).Distinct().ToList(),
                cancellationToken
            )
            .ConfigureAwait(false);

        foreach (var issue in IssuesOf(passed, offline, facts, now))
        {
            await _issues
                .RaiseAsync(issue, cancellationToken)
                .ConfigureAwait(false);
        }

        if (passed.Count > 0)
        {
            await _store
                .DeactivateAsync(passed, cancellationToken)
                .ConfigureAwait(false);
        }
    }



    /// <summary>
    /// A resort the booking site lists again puts right the issue that said it was skipped, for
    /// everyone who has one. One call to the issue store, however many resorts there are.
    /// </summary>
    private async Task ResolveOnlineAsync
    (
        IReadOnlyList<ActiveSearch> searches,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        // A resort no search that runs includes any more can still have an issue open: its search
        // was made inactive, or the resort was taken out of it. The store finds those.
        var backOnline = await _store
            .ReadResortsBackOnlineAsync(cancellationToken)
            .ConfigureAwait(false);
        var online = searches
            .SelectMany(search => search.Resorts)
            .Where(resort => resort.IsOnline)
            .Select(resort => resort.ResortId)
            .Concat(backOnline)
            .Distinct()
            .ToList();

        await _issues
            .ResolveEachAsync(IssueKind.ResortOffline, online, now, cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// The backstop for the issue that said a search's window had passed: activating the search with a
    /// window that has not passed puts it right at once (<see cref="Searches.SearchLifecycle"/>;
    /// Barefoot#938), and a search that runs puts right any that activation left open (DESIGN §12: it
    /// resolves when a new window is set). One call to the issue store, however many searches there are.
    /// </summary>
    private Task<int> ResolveWindowsAsync
    (
        IReadOnlyList<ActiveSearch> searches,
        HashSet<Guid> passed,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var running = searches
            .Select(search => search.SearchId)
            .Where(searchId => !passed.Contains(searchId))
            .Distinct()
            .ToList();

        return _issues.ResolveEachAsync(IssueKind.WindowPassed, running, now, cancellationToken);
    }



    /// <summary>
    /// One issue per search whose window passed, then one per owner and offline resort. A search
    /// or resort the store no longer knows gets none.
    /// </summary>
    private static List<NewIssue> IssuesOf
    (
        List<Guid> passed,
        List<(Guid SearchId, Guid ResortId)> offline,
        RunNoticeFacts facts,
        DateTimeOffset now
    )
    {
        var windows = passed
            .Where(facts.Searches.ContainsKey)
            .Select(searchId => RunIssues.WindowPassed(facts.Searches[searchId].OwnerId, searchId, facts.Searches[searchId].Name, now));
        var resorts = offline
            .Where(pair => facts.Searches.ContainsKey(pair.SearchId) && facts.ResortNames.ContainsKey(pair.ResortId))
            .Select(pair => (facts.Searches[pair.SearchId].OwnerId, pair.ResortId))
            .Distinct()
            .Select(pair => RunIssues.ResortOffline(pair.OwnerId, pair.ResortId, facts.ResortNames[pair.ResortId], now));

        return windows
            .Concat(resorts)
            .ToList();
    }
}
