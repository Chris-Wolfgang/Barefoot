namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Whether a room passes the digest filters of a search (DESIGN §4). Filters are applied when a
/// digest is built and when results are shown; the lookups always download everything.
/// </summary>
public static class RoomMatch
{
    /// <summary>
    /// Whether the digest shows the room.
    /// </summary>
    /// <param name="room">What the room result says.</param>
    /// <param name="filter">The digest filters of the search.</param>
    /// <returns>
    /// <see langword="true"/> when the room's level, view and type are each among the ones the
    /// filter allows (or the filter allows any), the room has every required feature, and the
    /// drive to its resort is not longer than the limit.
    /// </returns>
    public static bool Matches(RoomFacts room, RoomFilter filter)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(filter);

        return Allows(filter.LevelIds, room.LevelId)
            && Allows(filter.ViewIds, room.ViewId)
            && Allows(filter.TypeIds, room.TypeId)
            && filter.RequiredFeatureIds.IsSubsetOf(room.FeatureIds)
            && IsWithin(filter.MaxDriveMinutes, room.DriveMinutes);
    }



    /// <summary>
    /// A vocabulary with nothing chosen allows any value, also none. With something chosen, the
    /// room must have one of the chosen values; a room the site named no value for does not.
    /// </summary>
    private static bool Allows(IReadOnlySet<Guid> allowed, Guid? value)
    {
        return allowed.Count == 0
            || (value is { } named && allowed.Contains(named));
    }



    /// <summary>
    /// A resort whose drive time nobody has entered is not filtered out: the limit cannot be
    /// compared with what is not known.
    /// </summary>
    private static bool IsWithin(int? limit, int? minutes)
    {
        return limit is not { } most
            || minutes is not { } drive
            || drive <= most;
    }
}
