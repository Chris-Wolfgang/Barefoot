namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// How a person edits a search's run order (DESIGN §4; Barefoot#72): five steps from last to first.
/// <see cref="RunPriorities"/> says which stored run order each one stands for.
/// </summary>
public enum RunPriority
{
    /// <summary>Runs after every other step: run order 1.</summary>
    Low = 0,

    /// <summary>Run order 25.</summary>
    BelowNormal = 1,

    /// <summary>The run order of a search nobody has moved: 50.</summary>
    Normal = 2,

    /// <summary>Run order 75.</summary>
    AboveNormal = 3,

    /// <summary>Runs before every other step: run order 99.</summary>
    High = 4,
}
