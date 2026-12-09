using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// How the list of searches can be ordered (DESIGN §4; ADR 0012 §5). Every field named here is
/// backed by an index.
/// </summary>
public static class SearchLists
{
    /// <summary>The name field: a search's name, whatever its case.</summary>
    public const string Name = "name";



    /// <summary>The fields the list of searches can be ordered by.</summary>
    public static IReadOnlyList<string> Fields { get; } = [Name];



    /// <summary>The order of the list when the caller names none: by name, A to Z.</summary>
    public static PageSort ByName { get; } = new(Name, IsDescending: false);
}
