namespace Wolfgang.Barefoot.Core.Keys;

/// <summary>
/// How serious an <see cref="ErrorCode"/> is for the person or program that receives it.
/// </summary>
public enum ErrorSeverity
{
    /// <summary>Nothing is wrong; the answer tells the caller something it may want to know.</summary>
    Information = 0,

    /// <summary>
    /// The request was refused for a reason the caller can correct, or one that passes if the caller
    /// waits and tries again, for example while the database wakes.
    /// </summary>
    Warning = 1,

    /// <summary>The request failed and the caller cannot correct it.</summary>
    Error = 2,
}
