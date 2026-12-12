namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// What became of an Admin's change to a resort or an airport.
/// </summary>
public enum ReferenceWriteOutcome
{
    /// <summary>The change was stored.</summary>
    Done = 0,

    /// <summary>There is no such row. Nothing was changed.</summary>
    NotFound = 1,

    /// <summary>The row has changed since the version the change was made at. Nothing was changed.</summary>
    Stale = 2,
}
