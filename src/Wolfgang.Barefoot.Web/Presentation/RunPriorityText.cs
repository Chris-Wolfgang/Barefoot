using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// The words a run priority is shown as (docs/mockups/v2; Barefoot#72): Low, Below normal, Normal,
/// Above normal and High.
/// </summary>
public static class RunPriorityText
{
    /// <summary>The five steps, from the last to run to the first.</summary>
    public static IReadOnlyList<RunPriority> Steps { get; } =
    [
        RunPriority.Low,
        RunPriority.BelowNormal,
        RunPriority.Normal,
        RunPriority.AboveNormal,
        RunPriority.High,
    ];



    /// <summary>The words for <paramref name="priority"/>.</summary>
    /// <param name="priority">One of the five steps.</param>
    /// <exception cref="ArgumentOutOfRangeException">The priority is not one of the five.</exception>
    public static string Of(RunPriority priority)
    {
        return priority switch
        {
            RunPriority.Low => "Low",
            RunPriority.BelowNormal => "Below normal",
            RunPriority.Normal => "Normal",
            RunPriority.AboveNormal => "Above normal",
            RunPriority.High => "High",
            _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "A run priority is one of the five steps from Low to High."),
        };
    }
}
