namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The digest filters of a search that say which rooms it shows (DESIGN §4): the levels, views and
/// types a room may have, the features it must have, and the longest drive to the resort. A filter
/// nobody set lets every room through.
/// </summary>
public sealed record RoomFilter
{
    /// <summary>A filter that lets every room through.</summary>
    public static RoomFilter None { get; } = new();



    /// <summary>The room levels a room may have, as vocabulary values; empty for any.</summary>
    public IReadOnlySet<Guid> LevelIds { get; init; } = new HashSet<Guid>();



    /// <summary>The room views a room may have, as vocabulary values; empty for any.</summary>
    public IReadOnlySet<Guid> ViewIds { get; init; } = new HashSet<Guid>();



    /// <summary>The room types a room may have, as vocabulary values; empty for any.</summary>
    public IReadOnlySet<Guid> TypeIds { get; init; } = new HashSet<Guid>();



    /// <summary>The features a room must have, every one of them, as vocabulary values.</summary>
    public IReadOnlySet<Guid> RequiredFeatureIds { get; init; } = new HashSet<Guid>();



    /// <summary>
    /// The longest drive from the gateway airport to the resort, in minutes, or
    /// <see langword="null"/> for no limit.
    /// </summary>
    public int? MaxDriveMinutes { get; init; }
}
