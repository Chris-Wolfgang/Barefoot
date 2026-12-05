using System.Globalization;

namespace Wolfgang.Barefoot.Core.Concurrency;

/// <summary>
/// The ETag of a row: its <c>Version</c> in quotes (ADR 0012 §3). The tag is strong; a row that was
/// never saved has version 0 and the tag <c>"0"</c>.
/// </summary>
public static class EntityTag
{
    private const char Quote = '"';



    /// <summary>
    /// The tag of a version, for example <c>"7"</c>.
    /// </summary>
    /// <param name="version">The row's version, zero or more.</param>
    /// <exception cref="ArgumentOutOfRangeException">The version is negative.</exception>
    public static string Of(long version)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(version);

        return string.Create(CultureInfo.InvariantCulture, $"{Quote}{version}{Quote}");
    }



    /// <summary>
    /// Reads the version out of one strong tag.
    /// </summary>
    /// <param name="tag">What the caller sent, for example in <c>If-Match</c>.</param>
    /// <param name="version">The version the tag names.</param>
    /// <returns>
    /// <see langword="false"/> for anything that is not one of this application's tags: nothing at
    /// all, <c>*</c>, a weak tag, a list of tags, or quotes around something that is not a version.
    /// </returns>
    public static bool TryParse(string? tag, out long version)
    {
        version = 0;

        if (tag is null)
        {
            return false;
        }

        var text = tag.AsSpan().Trim();

        if (text.Length < 3 || text[0] != Quote || text[^1] != Quote)
        {
            return false;
        }

        var digits = text[1..^1];

        foreach (var character in digits)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }
        }

        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out version);
    }
}
