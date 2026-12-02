namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The digest of one search in one run, ready to be stored: the message and who it goes to
/// (ADR 0006 §1). Nothing is sent by storing it.
/// </summary>
public sealed record DigestToStore
{
    /// <summary>The run.</summary>
    public required Guid RunId { get; init; }



    /// <summary>The search the digest is about.</summary>
    public required Guid SearchId { get; init; }



    /// <summary>When the digest was built.</summary>
    public required DateTimeOffset CreatedUtc { get; init; }



    /// <summary>The subject line.</summary>
    public required string Subject { get; init; }



    /// <summary>The HTML part.</summary>
    public required string HtmlBody { get; init; }



    /// <summary>The plain-text part.</summary>
    public required string TextBody { get; init; }



    /// <summary>Who gets the message, one delivery each.</summary>
    public required IReadOnlyList<DigestAddress> Addresses { get; init; }
}
