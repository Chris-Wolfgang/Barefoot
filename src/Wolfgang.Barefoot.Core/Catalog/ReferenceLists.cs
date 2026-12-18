using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// How the lists of reference data can be ordered (DESIGN §7; ADR 0012 §5). Every field named
/// here is backed by an index.
/// </summary>
public static class ReferenceLists
{
    /// <summary>The field every list of reference data is ordered by: the code.</summary>
    public const string Code = "code";

    /// <summary>The fields the list of airports can be ordered by.</summary>
    public static IReadOnlyList<string> AirportFields { get; } = [Code];

    /// <summary>The fields the list of resorts can be ordered by.</summary>
    public static IReadOnlyList<string> ResortFields { get; } = [Code];

    /// <summary>The order of a list of reference data when the caller names none: by code, A to Z.</summary>
    public static PageSort ByCode { get; } = new(Code, IsDescending: false);

    /// <summary>The field the list of room vocabulary values is ordered by: the value's text.</summary>
    public const string Value = "value";

    /// <summary>The fields the list of room vocabulary values can be ordered by.</summary>
    public static IReadOnlyList<string> VocabularyFields { get; } = [Value];

    /// <summary>The order of the list of room vocabulary values when the caller names none: by text, A to Z.</summary>
    public static PageSort ByValue { get; } = new(Value, IsDescending: false);
}
