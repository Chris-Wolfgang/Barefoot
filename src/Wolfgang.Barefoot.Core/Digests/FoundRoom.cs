namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// One room a run found for a search, as a digest reads it: the stay, the room, what the digest
/// filters look at, and the price. Nothing is filtered out: a digest decides what it shows.
/// </summary>
public sealed record FoundRoom
{
    /// <summary>The search's want for the stay; the flight sets found for the stay hang off it.</summary>
    public required Guid SearchItemId { get; init; }



    /// <summary>The resort.</summary>
    public required Guid ResortId { get; init; }



    /// <summary>The check-in date.</summary>
    public required DateOnly CheckIn { get; init; }



    /// <summary>The check-out date.</summary>
    public required DateOnly CheckOut { get; init; }



    /// <summary>The room category; with the resort and the check-in date it identifies a price over time.</summary>
    public required Guid RoomCategoryId { get; init; }



    /// <summary>The room's name.</summary>
    public required string RoomName { get; init; }



    /// <summary>
    /// The id of the stored room result. A digest does not read it; the Results screen names a row
    /// by it.
    /// </summary>
    public Guid RoomResultId { get; init; }



    /// <summary>
    /// The room category's code as the site writes it. A digest does not read it; the Results
    /// screen compares a room across runs by it (DESIGN §7).
    /// </summary>
    public string RoomCategoryCode { get; init; } = "";



    /// <summary>The room's level, or <see langword="null"/> when it was not read.</summary>
    public NamedValue? Level { get; init; }



    /// <summary>The room's view, or <see langword="null"/> when it was not read.</summary>
    public NamedValue? View { get; init; }



    /// <summary>The room's type, or <see langword="null"/> when it was not read.</summary>
    public NamedValue? Type { get; init; }



    /// <summary>The room's features, in the order of their names.</summary>
    public IReadOnlyList<NamedValue> Features { get; init; } = [];



    /// <summary>Whether the site shows the room as sold out.</summary>
    public bool IsSoldOut { get; init; }



    /// <summary>The price of the stay, or <see langword="null"/> when the site gave none.</summary>
    public decimal? TotalAmount { get; init; }



    /// <summary>The price before the promotion, or <see langword="null"/> when the site gave none.</summary>
    public decimal? RegularAmount { get; init; }



    /// <summary>The promotion the site names, or <see langword="null"/> for none.</summary>
    public string? Promotion { get; init; }
}
