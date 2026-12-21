namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// How the work of a run ended.
/// </summary>
internal enum RunEnd
{
    /// <summary>No work was left to claim.</summary>
    Done = 0,

    /// <summary>The operator stopped the scraper (Barefoot#87).</summary>
    Stopped = 1,

    /// <summary>The API said the run is no longer in progress: it was ended elsewhere.</summary>
    EndedByApi = 2,

    /// <summary>Too many lookups in a row failed on the site, and the run was aborted (Barefoot#78).</summary>
    Tripped = 3,
}
