namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// What became of a write to a stored search (<see cref="ISearchStore"/>).
/// </summary>
public enum SearchWriteOutcome
{
    /// <summary>The write was stored.</summary>
    Stored = 0,

    /// <summary>There is no such search, or it is not seen. Nothing was stored.</summary>
    NotFound = 1,

    /// <summary>The search is no longer at the version the caller read. Nothing was stored.</summary>
    Stale = 2,

    /// <summary>The owner already has a search with the name. Nothing was stored.</summary>
    NameTaken = 3,

    /// <summary>
    /// The definition names a resort, airport, room value or recipient the search cannot name.
    /// Nothing was stored.
    /// </summary>
    ChoiceUnknown = 4,



    /// <summary>
    /// The search may not be changed that way: a delete of a search that is not a Draft, or of one
    /// that has run. Nothing was stored.
    /// </summary>
    StatusConflict = 5,
}
