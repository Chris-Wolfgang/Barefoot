namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// One resort of a search, as a digest reads it.
/// </summary>
/// <param name="Id">The resort.</param>
/// <param name="Code">The resort's code.</param>
/// <param name="Name">The resort's full name.</param>
/// <param name="ShortName">The resort's short name, or <see langword="null"/> when it has none.</param>
/// <param name="DriveMinutes">The drive from the gateway airport, in minutes, or <see langword="null"/> when nobody has entered it.</param>
/// <param name="WasLookedUp">
/// Whether the run planned lookups for the resort. A resort the booking site did not list when the
/// run started has none.
/// </param>
public sealed record DigestSearchResort
(
    Guid Id,
    string Code,
    string Name,
    string? ShortName,
    int? DriveMinutes,
    bool WasLookedUp
);
