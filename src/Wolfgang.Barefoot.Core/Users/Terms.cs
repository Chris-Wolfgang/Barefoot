namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// The terms of use a person accepts once per version (ADR 0008 §6).
/// </summary>
public static class Terms
{
    /// <summary>
    /// The version of the terms now in force. The text ships with the deploy, so its version is a
    /// constant and not a setting (ADR 0011). Raise it by one whenever the text changes in a way
    /// people have to accept again.
    /// </summary>
    public const int CurrentVersion = 1;
}
