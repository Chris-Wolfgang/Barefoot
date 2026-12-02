namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// How many rows a page of a list holds (ADR 0012 §5): 25 unless the caller asks, and never more
/// than 200.
/// </summary>
public static class PageSize
{
    /// <summary>The size of a page when the caller names none.</summary>
    public const int Default = 25;

    /// <summary>The most rows a page holds, whatever the caller asks for.</summary>
    public const int Max = 200;



    /// <summary>
    /// The size of the page to return.
    /// </summary>
    /// <param name="requested">The size the caller asked for, or <see langword="null"/> for none.</param>
    /// <param name="size">
    /// The size: <see cref="Default"/> for none asked, and <see cref="Max"/> for more than that.
    /// </param>
    /// <returns><see langword="false"/> when the caller asked for less than one row, which is a malformed request.</returns>
    public static bool TryResolve(int? requested, out int size)
    {
        size = Math.Min(requested ?? Default, Max);

        return size >= 1;
    }
}
