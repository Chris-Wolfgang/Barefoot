namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// The two values of a resort an Admin enters, as they are stored (DESIGN §7).
/// </summary>
/// <param name="ShortName">The name used in lists and digests.</param>
/// <param name="DriveMinutes">The drive from the gateway airport to the resort, in minutes.</param>
public sealed record ResortEdit(string ShortName, int DriveMinutes);
