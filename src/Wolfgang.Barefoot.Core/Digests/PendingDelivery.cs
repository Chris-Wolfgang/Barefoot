namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// One stored digest that waits to be sent to one address (ADR 0006 §1): exactly what is mailed.
/// </summary>
public sealed record PendingDelivery
{
    /// <summary>The delivery.</summary>
    public required Guid Id { get; init; }

    /// <summary>The search the digest is for.</summary>
    public required Guid SearchId { get; init; }

    /// <summary>The address the digest goes to.</summary>
    public required string Address { get; init; }

    /// <summary>The subject line.</summary>
    public required string Subject { get; init; }

    /// <summary>The HTML part.</summary>
    public required string HtmlBody { get; init; }

    /// <summary>The plain-text part.</summary>
    public required string TextBody { get; init; }
}
