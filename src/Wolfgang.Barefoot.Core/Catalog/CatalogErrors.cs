using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// The error codes of a catalog refresh.
/// </summary>
public static class CatalogErrors
{
    /// <summary>
    /// The safety rule refused the whole snapshot, and nothing was changed (ADR 0017 §6). The one
    /// argument is the sentence that says why.
    /// </summary>
    public static readonly ErrorCode SnapshotRefused =
        new("catalog.snapshot_refused", 422, "{0}");
}
