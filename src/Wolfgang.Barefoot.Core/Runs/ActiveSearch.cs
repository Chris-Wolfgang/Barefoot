using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// One active search as a new run reads it: what to look up, with the check-in window as its owner
/// set it and each resort as the catalog knows it on the day.
/// </summary>
public sealed record ActiveSearch
{
    /// <summary>The search.</summary>
    public required Guid SearchId { get; init; }



    /// <summary>The resorts of the search.</summary>
    public required IReadOnlyList<ActiveSearchResort> Resorts { get; init; }



    /// <summary>The check-in window, not yet resolved to dates.</summary>
    public required CheckInWindow Window { get; init; }



    /// <summary>The length of the stay in nights. At least one.</summary>
    public required int NightCount { get; init; }



    /// <summary>How many adults travel.</summary>
    public required int AdultCount { get; init; }



    /// <summary>How many children travel.</summary>
    public int ChildCount { get; init; }



    /// <summary>How many infants travel.</summary>
    public int InfantCount { get; init; }



    /// <summary>When the search runs relative to the others: 1 (last) to 99 (first).</summary>
    public required int RunOrder { get; init; }



    /// <summary>The cabin flights are wanted in, or <see langword="null"/> when the search includes no flights.</summary>
    public Cabin? Cabin { get; init; }



    /// <summary>The airports the party may depart from; empty when the search includes no flights.</summary>
    public IReadOnlyList<Guid> DepartureAirportIds { get; init; } = [];
}
