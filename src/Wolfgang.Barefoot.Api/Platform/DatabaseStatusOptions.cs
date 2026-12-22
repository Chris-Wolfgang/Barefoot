namespace Wolfgang.Barefoot.Api.Platform;

/// <summary>
/// Where the API asks the hosting platform whether the database is awake (ADR 0001 §5, DESIGN §12):
/// bootstrap configuration under <see cref="SectionName"/> (docs/SETTINGS.md). Not set by default, and
/// the status is then not known.
/// </summary>
internal sealed class DatabaseStatusOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "DatabaseStatus";

    /// <summary>The configuration key of <see cref="ResourceId"/>.</summary>
    public const string ResourceIdKey = SectionName + ":" + nameof(ResourceId);



    /// <summary>
    /// The Azure resource id of the database, for example
    /// <c>/subscriptions/{id}/resourceGroups/{group}/providers/Microsoft.Sql/servers/{server}/databases/{name}</c>;
    /// <see langword="null"/> or blank when the API does not ask.
    /// </summary>
    public string? ResourceId { get; set; }



    /// <summary>
    /// Whether <paramref name="resourceId"/> is blank, or names an Azure SQL database.
    /// </summary>
    /// <param name="resourceId">The value of <see cref="ResourceId"/>.</param>
    internal static bool IsValid(string? resourceId)
    {
        return string.IsNullOrWhiteSpace(resourceId)
            || (resourceId.StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase)
                && resourceId.Contains("/providers/Microsoft.Sql/servers/", StringComparison.OrdinalIgnoreCase)
                && resourceId.Contains("/databases/", StringComparison.OrdinalIgnoreCase)
                && !resourceId.Contains('?', StringComparison.Ordinal)
                && !resourceId.Contains('#', StringComparison.Ordinal));
    }
}
