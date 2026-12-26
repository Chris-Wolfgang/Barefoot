using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// A search as one run took it, read for building the search's digest: who it is for, what was
/// looked up, and the digest filters with their values named (DESIGN §4 and §9).
/// </summary>
public sealed record DigestSearch
{
    /// <summary>The search.</summary>
    public required Guid SearchId { get; init; }



    /// <summary>
    /// The search's part of the run: the id the Results screen takes, so a digest's links name the
    /// run by it (<see cref="IDigestLinks"/>).
    /// </summary>
    public Guid SearchRunId { get; init; }



    /// <summary>
    /// The search's <c>Version</c> when it was read. Its digest filters are read as the search has
    /// them now, so they are the ones of this version or of a later one.
    /// </summary>
    public long SearchVersion { get; init; }



    /// <summary>The search's name.</summary>
    public required string Name { get; init; }



    /// <summary>The owner of the search.</summary>
    public required Guid OwnerId { get; init; }



    /// <summary>The owner's sign-in address.</summary>
    public required string OwnerAddress { get; init; }

    /// <summary>The owner's IANA time zone, or <see langword="null"/> when the owner has chosen none.</summary>
    public string? OwnerTimeZoneId { get; init; }



    /// <summary>The addresses of the extra recipients the search mails, in the order of the addresses.</summary>
    public required IReadOnlyList<string> ExtraAddresses { get; init; }



    /// <summary>When the run started.</summary>
    public required DateTimeOffset RunStartedUtc { get; init; }



    /// <summary>The first check-in the search's window resolved to for the run.</summary>
    public required DateOnly FirstCheckIn { get; init; }



    /// <summary>The last check-in the search's window resolved to for the run.</summary>
    public required DateOnly LastCheckIn { get; init; }



    /// <summary>Why the run left the search out, or <see langword="null"/> when it did not.</summary>
    public string? SkipReason { get; init; }



    /// <summary>The nights of the stay.</summary>
    public required int NightCount { get; init; }



    /// <summary>The adults.</summary>
    public required int AdultCount { get; init; }



    /// <summary>The children.</summary>
    public int ChildCount { get; init; }



    /// <summary>The infants.</summary>
    public int InfantCount { get; init; }



    /// <summary>The codes of the departure airports, in order; none when the search has no flights.</summary>
    public required IReadOnlyList<string> DepartureAirportCodes { get; init; }



    /// <summary>The cabin, or <see langword="null"/> when the search has no flights.</summary>
    public Cabin? Cabin { get; init; }



    /// <summary>The room levels a room may have; none for any level.</summary>
    public required IReadOnlyList<NamedValue> Levels { get; init; }



    /// <summary>The views a room may have; none for any view.</summary>
    public required IReadOnlyList<NamedValue> Views { get; init; }



    /// <summary>The room types a room may be; none for any type.</summary>
    public required IReadOnlyList<NamedValue> Types { get; init; }



    /// <summary>The features a room must have, every one of them.</summary>
    public required IReadOnlyList<NamedValue> RequiredFeatures { get; init; }



    /// <summary>The most a room may cost in total, or <see langword="null"/> for no limit.</summary>
    public decimal? MaxTotalAmount { get; init; }



    /// <summary>The longest drive to the resort in minutes, or <see langword="null"/> for no limit.</summary>
    public int? MaxDriveMinutes { get; init; }



    /// <summary>The longest flight time each way in minutes, or <see langword="null"/> for no limit.</summary>
    public int? MaxFlightMinutes { get; init; }



    /// <summary>The most stops each way, or <see langword="null"/> for no limit.</summary>
    public int? MaxStopCount { get; init; }



    /// <summary>The resorts of the search, in the order of their names.</summary>
    public required IReadOnlyList<DigestSearchResort> Resorts { get; init; }
}
