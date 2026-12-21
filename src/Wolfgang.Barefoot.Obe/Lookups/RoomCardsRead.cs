using Wolfgang.Barefoot.Obe.Rooms;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// What <see cref="ObeScripts.RoomCards"/> hands back.
/// </summary>
/// <param name="Cards">The texts of every card, in page order.</param>
/// <param name="Unmatched">How many category codes were found on no card of their own.</param>
internal sealed record RoomCardsRead(IReadOnlyList<RoomCardTexts> Cards, int Unmatched);
