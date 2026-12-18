namespace Wolfgang.Barefoot.Contracts.Runs;

/// <summary>
/// What kind of trouble made the worker stop a run (Barefoot#78). An Editor sees only the plain
/// note each kind stands for, never the worker's own reason (DESIGN §12).
/// </summary>
public enum AbortKind
{
    /// <summary>The site is down, does not answer or answers too slowly.</summary>
    SiteNotResponding = 0,

    /// <summary>The site refuses the worker's requests, for example with 403 or 429.</summary>
    SiteBlocked = 1,

    /// <summary>The site's pages no longer look the way the worker reads them.</summary>
    SiteChanged = 2,
}
