using System.Globalization;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// How the history of runs can be ordered (DESIGN §12; ADR 0012 §5). Every field named here is
/// backed by an index.
/// </summary>
public static class RunLists
{
    /// <summary>The started field: when a run was created.</summary>
    public const string Started = "started";



    /// <summary>The fields the history of runs can be ordered by.</summary>
    public static IReadOnlyList<string> Fields { get; } = [Started];



    /// <summary>The order of the history when the caller names none: the latest run first.</summary>
    public static PageSort Latest { get; } = new(Started, IsDescending: true);



    /// <summary>
    /// The sort value a cursor carries for an instant: the instant in UTC, round-trip format.
    /// </summary>
    /// <param name="instant">When the run was created.</param>
    public static string SortValueOf(DateTimeOffset instant)
    {
        return instant
            .ToUniversalTime()
            .ToString("O", CultureInfo.InvariantCulture);
    }



    /// <summary>
    /// Reads the instant a cursor's sort value holds, as <see cref="SortValueOf"/> wrote it.
    /// </summary>
    /// <param name="sortValue">The sort value of a cursor.</param>
    /// <param name="instant">The instant, when the value could be read.</param>
    /// <returns><see langword="true"/> when the value is an instant in round-trip format.</returns>
    public static bool TryReadSortValue(string sortValue, out DateTimeOffset instant)
    {
        return DateTimeOffset.TryParseExact
        (
            sortValue,
            "O",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out instant
        );
    }
}
