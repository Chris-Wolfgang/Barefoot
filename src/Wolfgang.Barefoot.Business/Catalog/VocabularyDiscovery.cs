using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// Finds the room-vocabulary values in what a lookup read (DESIGN §7; Barefoot#93): the levels, views,
/// types and features of the rooms. The vocabularies are discovered from results and never typed in.
/// </summary>
public static class VocabularyDiscovery
{
    /// <summary>
    /// Every value the rooms show, each once, in the order of its vocabulary and then of the value.
    /// </summary>
    /// <remarks>
    /// A value is taken without the spaces around it, and an empty one is left out. Two values are the
    /// same when they are equal character by character, as the database compares them
    /// (docs/DATABASE-CONVENTIONS.md, Types): "Ocean view" and "Ocean View" are two values.
    /// </remarks>
    /// <param name="rooms">The rooms a lookup read.</param>
    public static IReadOnlyList<VocabularyTerm> In(IEnumerable<ScrapedRoom> rooms)
    {
        ArgumentNullException.ThrowIfNull(rooms);

        return rooms
            .SelectMany(TermsOf)
            .Where(term => term.Value.Length > 0)
            .Distinct()
            .OrderBy(term => term.Kind)
            .ThenBy(term => term.Value, StringComparer.Ordinal)
            .ToList();
    }



    private static IEnumerable<VocabularyTerm> TermsOf(ScrapedRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);

        return
        [
            Term(VocabularyKind.RoomLevel, room.Level),
            Term(VocabularyKind.RoomView, room.View),
            Term(VocabularyKind.RoomType, room.Type),
            .. room.Features.Select(feature => Term(VocabularyKind.RoomFeature, feature)),
        ];
    }



    private static VocabularyTerm Term(VocabularyKind kind, string? value)
    {
        return new VocabularyTerm(kind, value?.Trim() ?? string.Empty);
    }
}
