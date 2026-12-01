namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// What a room result says that the digest filters look at (<see cref="RoomMatch"/>).
/// </summary>
/// <param name="LevelId">The room's level as a vocabulary value, or <see langword="null"/> when the site named none.</param>
/// <param name="ViewId">The room's view, or <see langword="null"/> when the site named none.</param>
/// <param name="TypeId">The room's type, or <see langword="null"/> when the site named none.</param>
/// <param name="FeatureIds">The room's features.</param>
/// <param name="DriveMinutes">
/// The drive from the gateway airport to the room's resort, in minutes, or <see langword="null"/>
/// when nobody has entered it.
/// </param>
public sealed record RoomFacts
(
    Guid? LevelId,
    Guid? ViewId,
    Guid? TypeId,
    IReadOnlySet<Guid> FeatureIds,
    int? DriveMinutes
);
