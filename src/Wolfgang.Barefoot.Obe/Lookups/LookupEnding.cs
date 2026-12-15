namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// How a lookup that threw has ended (Barefoot#87).
/// </summary>
public enum LookupEnding
{
    /// <summary>
    /// The operator asked the scraper to stop: the lookup is not a failure and is tried again on
    /// resume.
    /// </summary>
    Cancelled,

    /// <summary>
    /// Anything else, including a wait on the page that ran out of time: the lookup failed.
    /// </summary>
    Failed,
}
