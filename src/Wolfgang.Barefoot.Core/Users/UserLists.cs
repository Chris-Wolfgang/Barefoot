using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// How the list of people can be ordered (ADR 0012 §5). Every field named here is backed by an
/// index.
/// </summary>
public static class UserLists
{
    /// <summary>The name field: a person's display name.</summary>
    public const string Name = "name";



    /// <summary>The fields the list of people can be ordered by.</summary>
    public static IReadOnlyList<string> Fields { get; } = [Name];



    /// <summary>The order of the list when the caller names none: by name, A to Z.</summary>
    public static PageSort ByName { get; } = new(Name, IsDescending: false);
}
