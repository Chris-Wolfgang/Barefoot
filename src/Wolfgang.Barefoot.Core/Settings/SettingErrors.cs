using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Settings;

/// <summary>
/// The error codes of the settings registry as an Admin reads and edits it (ADR 0011 §2).
/// </summary>
public static class SettingErrors
{
    /// <summary>No setting of the registry has the name. Its argument is the name that was given.</summary>
    public static readonly ErrorCode NotFound =
        new("setting.not_found", 404, "There is no setting called '{0}'.", ErrorSeverity.Warning);
}
