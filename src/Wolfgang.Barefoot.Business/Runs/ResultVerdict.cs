namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// What happens to a reported result (<see cref="ResultAcceptance"/>; ADR 0003, attempt token).
/// </summary>
public enum ResultVerdict
{
    /// <summary>No verdict was given. It is what a value nobody set holds.</summary>
    NotSet = 0,

    /// <summary>The result is the first for the current attempt: it is stored.</summary>
    Store = 1,

    /// <summary>
    /// The same result was stored before for this attempt. Nothing is stored twice, and the caller
    /// gets the first answer again.
    /// </summary>
    Repeat = 2,

    /// <summary>
    /// A different result was stored before for this attempt. The repeat is refused with <c>422</c>.
    /// </summary>
    Conflict = 3,

    /// <summary>
    /// The attempt is not the current one, or its lease ran out before a result came. The result is
    /// refused with <c>409 run.attempt_superseded</c> and nothing changes.
    /// </summary>
    Superseded = 4,
}
