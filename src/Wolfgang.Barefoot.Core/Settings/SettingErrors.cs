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



    /// <summary>
    /// The value is not one of the setting's type, or the setting's validator refuses it (ADR 0011
    /// §5). Its arguments are the setting's name and the sentence that says why.
    /// </summary>
    public static readonly ErrorCode ValueInvalid =
        new("setting.value_invalid", 422, "The value of {0} is refused. {1}", ErrorSeverity.Warning);
}
