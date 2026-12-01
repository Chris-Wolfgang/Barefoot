namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The line under a room's name on a digest card: its level, view, type and features
/// (DESIGN §9), for example "Club level · ocean view · private pool · soaking tub".
/// </summary>
public static class RoomAmenities
{
    /// <summary>
    /// The parts of the line, in the order to show them: level, view, type, then the features in
    /// the order of their names, each once.
    /// </summary>
    /// <param name="levelName">The room's level, or <see langword="null"/> when the site gave none.</param>
    /// <param name="viewName">The room's view, or <see langword="null"/> when the site gave none.</param>
    /// <param name="typeName">The room's type, or <see langword="null"/> when the site gave none.</param>
    /// <param name="featureNames">The room's features.</param>
    /// <returns>The parts; empty when the room has none of them.</returns>
    public static IReadOnlyList<string> Of
    (
        string? levelName,
        string? viewName,
        string? typeName,
        IEnumerable<string> featureNames
    )
    {
        ArgumentNullException.ThrowIfNull(featureNames);

        var features = featureNames
            .Select(name => name.Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase);

        string?[] parts =
        [
            Named(levelName, " level"),
            Named(viewName, " view"),
            Named(typeName, suffix: ""),
            .. features,
        ];

        return parts
            .OfType<string>()
            .ToList();
    }



    /// <summary>
    /// A value with what it is, or <see langword="null"/> when the room has no such value.
    /// </summary>
    private static string? Named(string? name, string suffix)
    {
        return string.IsNullOrWhiteSpace(name)
            ? null
            : name.Trim() + suffix;
    }
}
