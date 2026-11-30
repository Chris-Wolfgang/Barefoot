namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Why a run leaves an active search out (<see cref="RunPlanner"/>).
/// </summary>
public enum SkipKind
{
    /// <summary>No reason was given. It is what a value nobody set holds.</summary>
    NotSet = 0,

    /// <summary>The one-time check-in window of the search has passed (DESIGN §4).</summary>
    WindowPassed = 1,

    /// <summary>The booking site lists none of the resorts of the search on the day.</summary>
    NoResortOnline = 2,
}
