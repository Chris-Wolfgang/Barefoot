namespace Wolfgang.Barefoot.Contracts.Searches;

/// <summary>
/// One resort of a search, as a row of the searches list shows it (DESIGN §12; Barefoot#73).
/// </summary>
/// <param name="Name">The resort's short name, or its full name when no Admin has given it a short one.</param>
/// <param name="IsOffline">
/// Whether the latest catalog snapshot no longer lists the resort, so that runs leave it out.
/// </param>
public sealed record SearchResortResponse
(
    string Name,
    bool IsOffline
);
