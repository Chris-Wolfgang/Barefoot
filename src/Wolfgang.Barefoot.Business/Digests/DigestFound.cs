using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// What one run found for a search: its rooms, and the round trips of its stays.
/// </summary>
/// <param name="Rooms">Every room the run found for the search.</param>
/// <param name="Fares">Every round trip the run found for the search's stays; empty without flights.</param>
public sealed record DigestFound(IReadOnlyList<FoundRoom> Rooms, IReadOnlyList<FoundFare> Fares);
