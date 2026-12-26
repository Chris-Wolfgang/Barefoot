using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// How a run ended, for the run as a whole and for each search in it, derived from where its
/// lookups stand when the run is finished (Barefoot#80; DESIGN §5).
/// </summary>
/// <remarks>
/// A lookup is done when the site answered: with a result, or by saying that it does not offer
/// what was asked (ADR 0017 §9). A lookup that failed, or that nobody got to, is not done.
/// The outcome is never <see cref="RunStatus.InProgress"/>: a finished run always says how it ended.
/// </remarks>
public static class RunOutcome
{
    /// <summary>
    /// The outcome over a set of lookups: those of a whole run, or those one search wants.
    /// </summary>
    /// <param name="lookups">Where each lookup stands, room lookups and flight sets alike.</param>
    /// <returns>
    /// <see cref="RunStatus.Complete"/> when every lookup is done, <see cref="RunStatus.Failed"/> when
    /// none is (also when there is no lookup at all), and <see cref="RunStatus.Incomplete"/> otherwise.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">A lookup has a status no row is stored with.</exception>
    public static RunStatus Of(IEnumerable<WorkStatus> lookups)
    {
        ArgumentNullException.ThrowIfNull(lookups);

        var anyDone = false;
        var anyNotDone = false;

        foreach (var status in lookups)
        {
            if (IsDone(status))
            {
                anyDone = true;
            }
            else
            {
                anyNotDone = true;
            }
        }

        if (!anyDone)
        {
            return RunStatus.Failed;
        }

        return anyNotDone
            ? RunStatus.Incomplete
            : RunStatus.Complete;
    }



    /// <summary>
    /// The outcome of each search, from the lookups it wants. A lookup that failed counts against
    /// every search that wants it.
    /// </summary>
    /// <param name="wanted">One entry per search and lookup it wants.</param>
    /// <returns>The outcome by search. A search that wants no lookup is not in it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A lookup has a status no row is stored with.</exception>
    public static IReadOnlyDictionary<Guid, RunStatus> BySearch(IEnumerable<WantedLookup> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);

        return wanted
            .GroupBy(lookup => lookup.SearchId, lookup => lookup.Status)
            .ToDictionary(search => search.Key, Of);
    }



    /// <summary>
    /// The outcome of every search of a run that is being ended, from where its work stands. A
    /// search with nothing done, which includes a search the run left out, is Failed.
    /// </summary>
    /// <param name="work">Where the work of the run stands.</param>
    /// <returns>The outcome by search, for each search the run covers or left out.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A lookup has a status no row is stored with.</exception>
    public static IReadOnlyDictionary<Guid, RunStatus> ForEverySearch(RunWork work)
    {
        ArgumentNullException.ThrowIfNull(work);

        var derived = BySearch(work.Wanted.Select(wanted => new WantedLookup(wanted.SearchId, wanted.Status)));

        return work
            .CoveredSearchIds
            .Concat(work.SkippedSearchIds)
            .ToDictionary(search => search, search => derived.GetValueOrDefault(search, RunStatus.Failed));
    }



    /// <summary>
    /// Whether a lookup is done: the site answered, with a result or with "not available".
    /// </summary>
    /// <param name="status">Where the lookup stands.</param>
    /// <exception cref="ArgumentOutOfRangeException">The status is one no row is stored with.</exception>
    public static bool IsDone(WorkStatus status)
    {
        return status switch
        {
            WorkStatus.Succeeded or WorkStatus.NotAvailable => true,
            WorkStatus.Pending or WorkStatus.Failed => false,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "The status is not one a lookup is stored with."),
        };
    }



    /// <summary>
    /// Whether nothing is left to look up: every lookup has a result or an error. It is what moves
    /// a search to <see cref="SearchRunStage.Downloaded"/>.
    /// </summary>
    /// <param name="lookups">Where each lookup stands.</param>
    /// <exception cref="ArgumentOutOfRangeException">A lookup has a status no row is stored with.</exception>
    public static bool IsSettled(IEnumerable<WorkStatus> lookups)
    {
        ArgumentNullException.ThrowIfNull(lookups);

        return lookups.All(status => IsDone(status) || status == WorkStatus.Failed);
    }
}
