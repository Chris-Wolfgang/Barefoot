namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// The free text a run keeps about itself, as it is stored: what started it, which worker claimed
/// a piece of work, and why it was aborted.
/// </summary>
public static class RunText
{
    /// <summary>The most characters of an abort reason: the length of the column.</summary>
    public const int MaxAbortReasonLength = 500;

    /// <summary>The most characters of a trigger and of a worker's name: the length of their columns.</summary>
    public const int MaxNameLength = 200;



    /// <summary>
    /// The text without the spaces around it, and no longer than the column that stores it. A longer
    /// text is cut: it is a note for a person, and a run must not fail to start, to be claimed or
    /// to be aborted over its length.
    /// </summary>
    /// <param name="text">The text as it was given.</param>
    /// <param name="length">The most characters that are stored.</param>
    public static string Within(string text, int length)
    {
        ArgumentNullException.ThrowIfNull(text);
        // Stryker disable once Statement : the slice below is Substring(0, length), which throws the same exception for the same parameter.
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        var trimmed = text.Trim();

        return trimmed[..Math.Min(trimmed.Length, length)];
    }
}
