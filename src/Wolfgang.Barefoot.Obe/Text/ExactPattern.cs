using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// A regular expression that reads one piece of page text exactly (DESIGN §3): anchored by its
/// pattern, run without backtracking, culture-invariant, and given up after <see cref="Timeout"/>.
/// A match that runs out of time is no match, so text the site garbles is an error for that item,
/// never a hang.
/// </summary>
internal sealed class ExactPattern
{
    /// <summary>
    /// How long one match may take. Text from a page is short; a match that takes longer is not
    /// what was looked for.
    /// </summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(100);

    private readonly Regex _regex;



    /// <summary>
    /// Builds the expression.
    /// </summary>
    /// <param name="pattern">
    /// The pattern, which starts with <c>\A</c> and ends with <c>\z</c> and names the groups it
    /// reads.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="pattern"/> is not anchored at both ends.</exception>
    internal ExactPattern([StringSyntax(StringSyntaxAttribute.Regex)] string pattern)
        : this(pattern, Timeout)
    {
    }



    /// <summary>
    /// Builds the expression with another time limit, so a test can make a match run out of time.
    /// </summary>
    /// <param name="pattern">The pattern, anchored at both ends.</param>
    /// <param name="timeout">How long one match may take.</param>
    /// <exception cref="ArgumentException"><paramref name="pattern"/> is not anchored at both ends.</exception>
    internal ExactPattern([StringSyntax(StringSyntaxAttribute.Regex)] string pattern, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        if (!pattern.StartsWith(@"\A", StringComparison.Ordinal) || !pattern.EndsWith(@"\z", StringComparison.Ordinal))
        {
            throw new ArgumentException(@"An exact pattern starts with \A and ends with \z.", nameof(pattern));
        }

        _regex = new Regex
        (
            pattern,
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking | RegexOptions.ExplicitCapture,
            timeout
        );
    }



    /// <summary>
    /// Matches the whole text.
    /// </summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <param name="match">The match, when there is one.</param>
    /// <returns>
    /// <see langword="false"/> when there is no text, the text does not match, or the match ran out
    /// of time.
    /// </returns>
    internal bool TryMatch(string? text, [NotNullWhen(true)] out Match? match)
    {
        match = null;

        if (text is null)
        {
            return false;
        }

        Match found;

        try
        {
            found = _regex.Match(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }

        if (!found.Success)
        {
            return false;
        }

        match = found;

        return true;
    }
}
