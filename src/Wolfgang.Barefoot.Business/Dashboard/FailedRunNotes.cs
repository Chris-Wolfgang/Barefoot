using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Business.Dashboard;

/// <summary>
/// The note an Editor sees on a run that the worker stopped: a few plain words about what went
/// wrong with the site, never the worker's own reason, which only an Admin sees (DESIGN §12;
/// Barefoot#78).
/// </summary>
public static class FailedRunNotes
{
    /// <summary>The note on a run the site did not answer.</summary>
    public const string SiteNotResponding = "The site is down or not responding.";

    /// <summary>The note on a run the site refused.</summary>
    public const string SiteBlocked = "The site blocked our requests.";

    /// <summary>The note on a run whose pages the worker could no longer read.</summary>
    public const string SiteChanged = "The site has changed and the site reader needs an update.";

    /// <summary>The note on a run stopped for a kind of trouble the worker could not tell.</summary>
    public const string StoppedEarly = "The run stopped early.";



    /// <summary>
    /// The note for a kind of trouble.
    /// </summary>
    /// <param name="kind">What kind of trouble stopped the run, or <see langword="null"/> when the worker could not tell.</param>
    /// <returns>The note; <see cref="StoppedEarly"/> for no kind or one this build does not know.</returns>
    public static string Of(AbortKind? kind)
    {
        return kind switch
        {
            AbortKind.SiteNotResponding => SiteNotResponding,
            AbortKind.SiteBlocked => SiteBlocked,
            AbortKind.SiteChanged => SiteChanged,
            _ => StoppedEarly,
        };
    }
}
