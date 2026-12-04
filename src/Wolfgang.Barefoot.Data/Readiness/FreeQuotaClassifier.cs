using System.Text.RegularExpressions;

namespace Wolfgang.Barefoot.Data.Readiness;

/// <summary>
/// Tells one failure to connect from the others: the one that means the month's free allowance of
/// the database is used up (ADR 0001 §3). The database is then paused until the next month, so
/// trying again does not help.
/// </summary>
/// <remarks>
/// <para>
/// A failure is that one when an error in it has one of the given numbers, or when a message in it
/// matches the given pattern. Microsoft documents neither signal, which is why both are settings
/// and not constants of the code.
/// </para>
/// <para>
/// <c>Data</c> names no provider outside its migrations, so the host says how the numbers are read
/// from an exception of its provider.
/// </para>
/// </remarks>
public sealed class FreeQuotaClassifier
{
    /// <summary>The pattern the defaults use (ADR 0001 §1, <c>FreeQuotaMessagePattern</c>).</summary>
    public const string DefaultMessagePattern = "monthly free allowance|free limit";

    private readonly HashSet<int> _errorNumbers;

    private readonly Regex _message;

    private readonly Func<Exception, IEnumerable<int>> _errorNumbersOf;



    /// <summary>
    /// Makes a classifier.
    /// </summary>
    /// <param name="errorNumbers">The error numbers of the provider that mean the allowance is used up.</param>
    /// <param name="messagePattern">
    /// A regular expression. A failure whose message it matches, whatever the case of the letters,
    /// means the allowance is used up.
    /// </param>
    /// <param name="errorNumbersOf">
    /// Gives the error numbers one exception carries, and none for an exception that is not the
    /// provider's. It is asked about the failure and about each exception inside it.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="messagePattern"/> is empty, not a regular expression, or one the engine that cannot backtrack does not run.</exception>
    public FreeQuotaClassifier
    (
        IEnumerable<int> errorNumbers,
        string messagePattern,
        Func<Exception, IEnumerable<int>> errorNumbersOf
    )
    {
        ArgumentNullException.ThrowIfNull(errorNumbers);
        ArgumentException.ThrowIfNullOrWhiteSpace(messagePattern);
        ArgumentNullException.ThrowIfNull(errorNumbersOf);

        _errorNumbers = [.. errorNumbers];
        _message = PatternOf(messagePattern);
        _errorNumbersOf = errorNumbersOf;
    }



    /// <summary>
    /// The pattern as the engine that cannot backtrack runs it. That engine refuses a well-formed
    /// pattern with a lookaround, a backreference or an atomic group, and says so with a
    /// <see cref="NotSupportedException"/>; to a caller that is a pattern that is not valid, like any other.
    /// </summary>
    /// <exception cref="ArgumentException">The pattern is not a regular expression, or not one that engine runs.</exception>
    private static Regex PatternOf(string messagePattern)
    {
        try
        {
            return new Regex
            (
                messagePattern,
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking
            );
        }
        catch (NotSupportedException unsupported)
        {
            throw new ArgumentException(unsupported.Message, nameof(messagePattern), unsupported);
        }
    }



    /// <summary>The error numbers the defaults use (ADR 0001 §1, <c>FreeQuotaErrorNumbers</c>).</summary>
    public static IReadOnlyList<int> DefaultErrorNumbers { get; } = [42119];



    /// <summary>
    /// Whether <paramref name="failure"/>, or an exception inside it, says the allowance is used up.
    /// </summary>
    /// <param name="failure">What a failed attempt to connect threw.</param>
    /// <exception cref="ArgumentNullException"><paramref name="failure"/> is <see langword="null"/>.</exception>
    public bool IsExhausted(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        for (var exception = failure; exception is not null; exception = exception.InnerException)
        {
            if (_errorNumbersOf(exception).Any(_errorNumbers.Contains) || _message.IsMatch(exception.Message))
            {
                return true;
            }
        }

        return false;
    }



    /// <summary>
    /// When the allowance is given again: 00:00 UTC on the first day of the month after
    /// <paramref name="now"/>.
    /// </summary>
    /// <param name="now">The present instant, in any offset.</param>
    public static DateTimeOffset ResetsAtUtc(DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();

        return new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(1);
    }
}
