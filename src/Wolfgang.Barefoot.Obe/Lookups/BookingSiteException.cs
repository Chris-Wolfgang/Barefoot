using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// The booking site did not behave the way a lookup reads it: a page that no longer looks as
/// expected, an answer that refuses the scraper, or a server error (Barefoot#85). It ends the
/// lookup as failed, never as "no rooms", and says which kind of trouble it was, so that a tripped
/// breaker can tell the run why it stopped.
/// </summary>
public sealed class BookingSiteException : Exception
{
    /// <summary>
    /// Creates one for a page that changed.
    /// </summary>
    public BookingSiteException()
        : this(AbortKind.SiteChanged, "The booking site's page has changed.")
    {
    }



    /// <summary>
    /// Creates one for a page that changed.
    /// </summary>
    /// <param name="message">What is wrong.</param>
    public BookingSiteException(string message)
        : this(AbortKind.SiteChanged, message)
    {
    }



    /// <summary>
    /// Creates one for a page that changed, with what caused it.
    /// </summary>
    /// <param name="message">What is wrong.</param>
    /// <param name="innerException">What caused it.</param>
    public BookingSiteException(string message, Exception innerException)
        : base(message, innerException)
    {
        Kind = AbortKind.SiteChanged;
    }



    /// <summary>
    /// Creates one of a given kind.
    /// </summary>
    /// <param name="kind">The kind of trouble.</param>
    /// <param name="message">What is wrong.</param>
    public BookingSiteException(AbortKind kind, string message)
        : base(message)
    {
        Kind = kind;
    }



    /// <summary>
    /// The kind of trouble: <see cref="AbortKind.SiteChanged"/> for a page that no longer looks as
    /// expected, <see cref="AbortKind.SiteBlocked"/> for an answer that refuses the scraper, and
    /// <see cref="AbortKind.SiteNotResponding"/> for a server error.
    /// </summary>
    public AbortKind Kind { get; }
}
