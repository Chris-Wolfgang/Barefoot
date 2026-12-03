namespace Wolfgang.Barefoot.Core.Access;

/// <summary>
/// The app roles a caller can hold (ADR 0005): three for people and two held only by the
/// unattended tools. They are assigned in Entra and arrive as claims; these are their names.
/// </summary>
public static class AppRoles
{
    /// <summary>Everything, for every user.</summary>
    public const string Admin = "Admin";

    /// <summary>Creates, edits and deactivates their own searches, and reads what they found.</summary>
    public const string Editor = "Editor";

    /// <summary>Reads their own searches, results and digests.</summary>
    public const string Viewer = "Viewer";

    /// <summary>The scraper's service principal: executes runs and writes catalog snapshots.</summary>
    public const string Scraper = "Scraper";

    /// <summary>The digest sender's service principal: sends pending digests and reads their status.</summary>
    public const string DigestSender = "DigestSender";



    /// <summary>Every app role.</summary>
    public static IReadOnlyList<string> All { get; } = [Admin, Editor, Viewer, Scraper, DigestSender];
}
