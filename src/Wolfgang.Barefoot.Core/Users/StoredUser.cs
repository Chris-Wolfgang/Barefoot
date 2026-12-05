using Wolfgang.Barefoot.Contracts.Users;

namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// A person who has signed in, as the store holds them (ADR 0004 §8), with the one number about
/// them that is counted rather than stored.
/// </summary>
public sealed record StoredUser
{
    /// <summary>The person's object id in the directory.</summary>
    public required Guid Oid { get; init; }

    /// <summary>The person's name as the directory gave it at the last sign-in.</summary>
    public required string DisplayName { get; init; }

    /// <summary>The person's e-mail address as the directory gave it at the last sign-in.</summary>
    public required string Email { get; init; }

    /// <summary>The role the person last signed in with. It is for display only.</summary>
    public required UserRole Role { get; init; }

    /// <summary>When the person last signed in.</summary>
    public required DateTimeOffset LastSeenUtc { get; init; }

    /// <summary>The version of the terms the person accepted, or <see langword="null"/>.</summary>
    public int? DisclaimerVersionAccepted { get; init; }

    /// <summary>When the person accepted that version, or <see langword="null"/>.</summary>
    public DateTimeOffset? DisclaimerAcceptedUtc { get; init; }

    /// <summary>The IANA time zone the person reads times in, or <see langword="null"/>.</summary>
    public string? TimeZoneId { get; init; }

    /// <summary>How many adults a new search of theirs starts with.</summary>
    public required int DefaultAdultCount { get; init; }

    /// <summary>How many children a new search of theirs starts with.</summary>
    public required int DefaultChildCount { get; init; }

    /// <summary>How many infants a new search of theirs starts with.</summary>
    public required int DefaultInfantCount { get; init; }

    /// <summary>
    /// A sign-in older than this instant is no longer honoured, or <see langword="null"/> when the
    /// person was never signed out everywhere (ADR 0005).
    /// </summary>
    public DateTimeOffset? SessionsValidAfterUtc { get; init; }

    /// <summary>The row's version: the person's ETag (ADR 0012 §3).</summary>
    public required long Version { get; init; }

    /// <summary>How many of the person's searches are Active.</summary>
    public required int ActiveSearchCount { get; init; }
}
