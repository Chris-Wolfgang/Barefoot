namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The digest filters of a search with their values named: the second line of a digest's
/// "What was searched".
/// </summary>
public sealed record ShownFilters
{
    /// <summary>The names of the room levels a room may have; none for any level.</summary>
    public IReadOnlyList<string> LevelNames { get; init; } = [];



    /// <summary>The names of the views a room may have; none for any view.</summary>
    public IReadOnlyList<string> ViewNames { get; init; } = [];



    /// <summary>The names of the room types a room may be; none for any type.</summary>
    public IReadOnlyList<string> TypeNames { get; init; } = [];



    /// <summary>The names of the features a room must have, every one of them.</summary>
    public IReadOnlyList<string> RequiredFeatureNames { get; init; } = [];



    /// <summary>The most a room may cost in total, or <see langword="null"/> for no limit.</summary>
    public decimal? MaxTotalAmount { get; init; }



    /// <summary>The longest drive to the resort in minutes, or <see langword="null"/> for no limit.</summary>
    public int? MaxDriveMinutes { get; init; }



    /// <summary>The longest flight time each way in minutes, or <see langword="null"/> for no limit.</summary>
    public int? MaxFlightMinutes { get; init; }



    /// <summary>The most stops each way, or <see langword="null"/> for no limit.</summary>
    public int? MaxStopCount { get; init; }
}
